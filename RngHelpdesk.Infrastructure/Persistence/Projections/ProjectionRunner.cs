using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using RngHelpdesk.Domain.Common;
using RngHelpdesk.Infrastructure.Common; // where IProjectionHandler<T> lives
using RngHelpdesk.Infrastructure.Persistence.EventStore;
using System.Collections.Concurrent;
using System.Reflection;

namespace RngHelpdesk.Infrastructure.Persistence.Projections;

public sealed class ProjectionRunner
{
    private readonly IEventStore _eventStore;
    private readonly EventTypeRegistry _registry;
    private readonly IProjectionCheckpointStore _checkpoints;
    private readonly IEnumerable<object> _projectionInstances;
    private readonly ILogger<ProjectionRunner> _logger;

    private readonly ConcurrentDictionary<Type, List<(object instance, MethodInfo method, string projectionName)>> _dispatchMap = new();

    public ProjectionRunner(
        IEventStore eventStore,
        EventTypeRegistry registry,
        IProjectionCheckpointStore checkpoints,
        IEnumerable<object> projectionInstances,
        ILogger<ProjectionRunner>? logger = null)
    {
        _eventStore = eventStore;
        _registry = registry;
        _checkpoints = checkpoints;
        _projectionInstances = projectionInstances;
        _logger = logger ?? NullLogger<ProjectionRunner>.Instance;

        BuildDispatchMap();
    }

    /// <summary>
    /// Replays all events after each projection's checkpoint and applies them in global order.
    /// Each projection keeps its own checkpoint (last processed global position).
    /// </summary>
    public async Task RunAsync(CancellationToken ct = default)
    {
        foreach (var projection in _projectionInstances)
        {
            var projectionName = projection.GetType().Name;

            // When projection state is empty (e.g. after app restart), replay from 0 to rebuild it.
            // Otherwise we'd have a checkpoint but no in-memory state, causing "User not found" etc.
            var lastPos = projection is IProjectionState state && state.IsEmpty
                ? 0L
                : await _checkpoints.GetLastPositionAsync(projectionName);

            // Load all events after that position (ordered)
            var storedEvents = await _eventStore.LoadFromPositionAsync(lastPos, ct);

            // Apply in order, checkpointing after each successful application
            foreach (var stored in storedEvents)
            {
                ct.ThrowIfCancellationRequested();

                var clrType = _registry.GetType(stored.EventType);
                if (!TryGetHandlersFor(projectionName, clrType, out var handlers))
                    continue;

                var deserializedEvent = StoredEventDeserializer.Deserialize(stored, clrType);

                foreach (var (instance, method, _) in handlers)
                {
                    try
                    {
                        // Calls projection.Project((TEvent)deserializedEvent)
                        method.Invoke(instance, new object[] { deserializedEvent });
                    }
                    catch (Exception ex)
                    {
                        // Unwrap the reflection wrapper so the log shows the handler's own exception.
                        var cause = ex is TargetInvocationException { InnerException: { } inner } ? inner : ex;

                        // The checkpoint still advances past this event, so the projection misses
                        // it for good; this log line is the only record that it happened.
                        _logger.LogError(
                            cause,
                            "Projection {Projection} failed on event {EventType} at global position {GlobalPosition}; the event is skipped for this projection.",
                            projectionName, stored.EventType, stored.GlobalPosition);

                        // Isolate one broken projection handler from the rest of replay -- an
                        // unhandled throw here would otherwise propagate out of RunAsync and abort
                        // the outer foreach, so every projection queued after this one in
                        // _projectionInstances would silently never get replayed at all.
                    }
                }

                await _checkpoints.SavePositionAsync(projectionName, stored.GlobalPosition);
            }
        }
    }

    private bool TryGetHandlersFor(string projectionName, Type eventClrType,
        out List<(object instance, MethodInfo method, string projectionName)> handlers)
    {
        handlers = _dispatchMap.TryGetValue(eventClrType, out var list)
            ? list.Where(x => x.projectionName == projectionName).ToList()
            : new List<(object, MethodInfo, string)>();

        return handlers.Count > 0;
    }

    private void BuildDispatchMap()
    {
        foreach (var projection in _projectionInstances)
        {
            var projectionType = projection.GetType();
            var projectionName = projectionType.Name;

            // Find all interfaces like IProjectionHandler<TEvent>
            var handlerInterfaces = projectionType
                .GetInterfaces()
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IProjectionHandler<>))
                .ToList();

            foreach (var iface in handlerInterfaces)
            {
                var eventClrType = iface.GetGenericArguments()[0];

                var projectMethod = projectionType.GetMethod("Project", new[] { eventClrType });
                if (projectMethod is null)
                    throw new InvalidOperationException($"{projectionName} implements IProjectionHandler<{eventClrType.Name}> but has no Project({eventClrType.Name}) method.");

                _dispatchMap.AddOrUpdate(
                    eventClrType,
                    _ => new List<(object, MethodInfo, string)> { (projection, projectMethod, projectionName) },
                    (_, existing) =>
                    {
                        existing.Add((projection, projectMethod, projectionName));
                        return existing;
                    });
            }
        }
    }
}
using RngHelpdesk.Domain.Common;

namespace RngHelpdesk.Domain.Events;

/// <summary>
/// A clan event the site owns: name, category, window, what is measured, enrollment and points.
/// Not event sourced; it is a plain record whose lifecycle is Upcoming, Live, Finalizing, Completed, Cancelled.
/// The event always runs to its end; a target only decides the order of places.
/// </summary>
public sealed class ClanEvent
{
    public const int MaxNameLength = 100;
    public const int MaxDescriptionLength = 2000;
    public const int MaxMetrics = 10;
    public const int MaxMetricLength = 50;

    public long Id { get; private set; }
    public string Name { get; private set; } = default!;
    public string Description { get; private set; } = "";
    public EventCategory Category { get; private set; }
    public DateTimeOffset StartUtc { get; private set; }
    public DateTimeOffset EndUtc { get; private set; }
    public IReadOnlyList<string> Metrics { get; private set; } = [];
    /// <summary>XP race only: the amount that decides the order of places.</summary>
    public long? TargetAmount { get; private set; }
    public bool AutoEnroll { get; private set; }
    public long MinimumGain { get; private set; }
    public EventPoints Points { get; private set; } = EventPoints.Default;
    public EventStatus Status { get; private set; }
    public ulong CreatedBy { get; private set; }
    public DateTimeOffset CreatedUtc { get; private set; }

    private ClanEvent() { }

    /// <summary>Rebuilds a stored event.</summary>
    public static ClanEvent Restore(long id, string name, string description, EventCategory category,
        DateTimeOffset startUtc, DateTimeOffset endUtc, IReadOnlyList<string> metrics, long? targetAmount,
        bool autoEnroll, long minimumGain, EventPoints points, EventStatus status, ulong createdBy, DateTimeOffset createdUtc) =>
        new()
        {
            Id = id, Name = name, Description = description, Category = category, StartUtc = startUtc, EndUtc = endUtc,
            Metrics = metrics, TargetAmount = targetAmount, AutoEnroll = autoEnroll, MinimumGain = minimumGain,
            Points = points, Status = status, CreatedBy = createdBy, CreatedUtc = createdUtc
        };

    /// <summary>The minimum gain that earns participation points when staff do not set one.</summary>
    public static long DefaultMinimumGain(EventCategory category) => category switch
    {
        EventCategory.Bossing => 10,
        _ => 100_000
    };

    public static ClanEvent Create(ulong createdBy, string name, string? description, EventCategory category,
        DateTimeOffset startUtc, DateTimeOffset endUtc, IEnumerable<string> metrics, long? targetAmount,
        bool autoEnroll, long? minimumGain, EventPoints? points, DateTimeOffset now)
    {
        if (createdBy == 0)
            throw new DomainException("Staff id required.");

        var ev = new ClanEvent { CreatedBy = createdBy, CreatedUtc = now, Category = category, Status = EventStatus.Upcoming };
        ev.ApplyDetails(name, description, startUtc, endUtc, metrics, targetAmount, autoEnroll, minimumGain, points);

        if (ev.EndUtc <= now)
            throw new DomainException("The event must end in the future.");

        // A start in the past just means the event goes live on the next lifecycle tick.
        return ev;
    }

    /// <summary>
    /// Upcoming events can change anything except their category. Live events can change the name,
    /// description, end, minimum gain and points. Later states are frozen.
    /// </summary>
    public void Update(string name, string? description, DateTimeOffset startUtc, DateTimeOffset endUtc,
        IEnumerable<string> metrics, long? targetAmount, bool autoEnroll, long? minimumGain, EventPoints? points,
        DateTimeOffset now)
    {
        switch (Status)
        {
            case EventStatus.Upcoming:
                ApplyDetails(name, description, startUtc, endUtc, metrics, targetAmount, autoEnroll, minimumGain, points);
                break;

            case EventStatus.Live:
                var metricList = Metrics;
                var target = TargetAmount;
                var enroll = AutoEnroll;
                var start = StartUtc;
                ApplyDetails(name, description, start, endUtc, metricList, target, enroll, minimumGain, points);

                if (EndUtc <= now)
                    throw new DomainException("A live event must end in the future.");
                break;

            default:
                throw new DomainException($"A {Status.ToString().ToLowerInvariant()} event can no longer be edited.");
        }
    }

    public void Cancel()
    {
        if (Status is EventStatus.Completed or EventStatus.Cancelled)
            throw new DomainException($"A {Status.ToString().ToLowerInvariant()} event cannot be cancelled.");

        Status = EventStatus.Cancelled;
    }

    /// <summary>Upcoming to Live once the start has passed. Returns whether it changed.</summary>
    public bool Start(DateTimeOffset now)
    {
        if (Status != EventStatus.Upcoming || now < StartUtc)
            return false;

        Status = EventStatus.Live;
        return true;
    }

    /// <summary>Live to Finalizing once the end has passed. Returns whether it changed.</summary>
    public bool BeginFinalizing(DateTimeOffset now)
    {
        if (Status != EventStatus.Live || now < EndUtc)
            return false;

        Status = EventStatus.Finalizing;
        return true;
    }

    public void Complete()
    {
        if (Status != EventStatus.Finalizing)
            throw new DomainException("Only a finalizing event can complete.");

        Status = EventStatus.Completed;
    }

    private void ApplyDetails(string name, string? description, DateTimeOffset startUtc, DateTimeOffset endUtc,
        IEnumerable<string> metrics, long? targetAmount, bool autoEnroll, long? minimumGain, EventPoints? points)
    {
        name = (name ?? "").Trim();
        description = (description ?? "").Trim();

        if (name.Length == 0)
            throw new DomainException("An event needs a name.");

        if (name.Length > MaxNameLength)
            throw new DomainException($"The name can be at most {MaxNameLength} characters.");

        if (description.Length > MaxDescriptionLength)
            throw new DomainException($"The description can be at most {MaxDescriptionLength} characters.");

        if (endUtc <= startUtc)
            throw new DomainException("The event must end after it starts.");

        var metricList = metrics.Select(m => (m ?? "").Trim()).Where(m => m.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        if (metricList.Count == 0)
            throw new DomainException("An event needs at least one skill or boss to measure.");

        if (metricList.Count > MaxMetrics || metricList.Any(m => m.Length > MaxMetricLength))
            throw new DomainException($"At most {MaxMetrics} skills or bosses of {MaxMetricLength} characters each.");

        if (targetAmount is not null)
        {
            if (Category != EventCategory.XpRace)
                throw new DomainException("Only an XP race has a target.");

            if (targetAmount <= 0)
                throw new DomainException("The target must be greater than zero.");
        }

        if (minimumGain is < 0)
            throw new DomainException("The minimum gain cannot be negative.");

        var eventPoints = points ?? EventPoints.Default;
        eventPoints.Validate();

        Name = name;
        Description = description;
        StartUtc = startUtc;
        EndUtc = endUtc;
        Metrics = metricList;
        TargetAmount = targetAmount;
        AutoEnroll = autoEnroll;
        MinimumGain = minimumGain ?? DefaultMinimumGain(Category);
        Points = eventPoints;
    }
}

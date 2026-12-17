using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using RngHelpdesk.Domain.Common;
using RngHelpdesk.Domain.Users.Events;

namespace RngHelpdesk.Domain.Tests.Users;

/// <summary>
/// Stored events are rebuilt with System.Text.Json at startup (StoredEventDeserializer). An event whose
/// constructor parameters don't match its properties fails that rebuild, and the API then cannot start.
/// </summary>
public class EventDeserializationTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    public static IEnumerable<object[]> EventTypes() =>
        typeof(IEvent).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false } && typeof(IEvent).IsAssignableFrom(t))
            .Select(t => new object[] { t });

    [Theory]
    [MemberData(nameof(EventTypes))]
    public void EveryConstructorParameter_BindsToAProperty(Type eventType)
    {
        var ctors = eventType.GetConstructors();
        var ctor = ctors.SingleOrDefault(c => c.GetCustomAttribute<JsonConstructorAttribute>() is not null)
                   ?? (ctors.Length == 1 ? ctors[0] : ctors.Single(c => c.GetParameters().Length == 0));

        foreach (var p in ctor.GetParameters())
        {
            var property = eventType.GetProperties().SingleOrDefault(x =>
                string.Equals(x.Name, p.Name, StringComparison.OrdinalIgnoreCase));

            Assert.True(property is not null && property.PropertyType == p.ParameterType,
                $"{eventType.Name}: constructor parameter '{p.Name}' does not match a property.");
        }
    }

    [Fact]
    public void RenamedEvent_RoundTrips()
    {
        var original = RunescapeAccountRenamedEvent.Create(1, 2, "Old Name", "New Name");

        var copy = JsonSerializer.Deserialize<RunescapeAccountRenamedEvent>(JsonSerializer.Serialize(original), Options)!;

        Assert.Equal((original.ActingUserId, original.UserId, original.OldUsername, original.NewUsername, original.OccurredAt),
            (copy.ActingUserId, copy.UserId, copy.OldUsername, copy.NewUsername, copy.OccurredAt));
    }

    [Fact]
    public void DelinkedEvent_RoundTrips()
    {
        var original = RunescapeAccountDelinkedEvent.Create(1, 2, "Some Name");

        var copy = JsonSerializer.Deserialize<RunescapeAccountDelinkedEvent>(JsonSerializer.Serialize(original), Options)!;

        Assert.Equal((original.ActingUserId, original.UserId, original.Username, original.OccurredAt),
            (copy.ActingUserId, copy.UserId, copy.Username, copy.OccurredAt));
    }
}

namespace RngHelpdesk.Infrastructure.Persistence.Contexts;

/// <summary>The single shared-token row (always <see cref="Id"/> 1). Only the token's hash is kept.</summary>
public sealed class DinkTokenRow
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;
    public string TokenHash { get; set; } = default!;
    public DateTime RotatedUtc { get; set; }
    public long RotatedBy { get; set; }
}

public sealed class DinkChannelRow
{
    public int Id { get; set; }
    public string Name { get; set; } = default!;
    public string WebhookUrl { get; set; } = "";
    public bool IsPrimary { get; set; }
}

/// <summary>A type's route; a null <see cref="ChannelId"/> drops the type.</summary>
public sealed class DinkTypeRouteRow
{
    public string Type { get; set; } = default!;
    public int? ChannelId { get; set; }
}

/// <summary>The <c>dinkAccountHash</c> bound to an RSN (stored lower-cased) on first use.</summary>
public sealed class DinkAccountBindingRow
{
    public string Rsn { get; set; } = default!;
    public string AccountHash { get; set; } = default!;
    public DateTime BoundUtc { get; set; }
}

public sealed class DinkRequestLogRow
{
    public long Id { get; set; }
    public DateTime ReceivedUtc { get; set; }
    public string? Type { get; set; }
    public string? Rsn { get; set; }
    public string? AccountHash { get; set; }
    public bool Accepted { get; set; }
    public string Reason { get; set; } = default!;
    public string? DiscordOutcome { get; set; }
    public string? PayloadJson { get; set; }
}

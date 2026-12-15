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

/// <summary>The single Primary webhook row (always <see cref="Id"/> 1). Blank means none.</summary>
public sealed class DinkPrimaryWebhookRow
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;
    public string WebhookUrl { get; set; } = "";
}

/// <summary>A type's override (a <see cref="DinkTypes"/> key). Blank <see cref="WebhookUrl"/> uses Primary; <see cref="Drop"/> turns the type off.</summary>
public sealed class DinkTypeWebhookRow
{
    public string Type { get; set; } = default!;
    public string WebhookUrl { get; set; } = "";
    public bool Drop { get; set; }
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
    public string Outcome { get; set; } = "";
    public string Reason { get; set; } = default!;
    public string? DiscordOutcome { get; set; }
    public string? PayloadJson { get; set; }
}

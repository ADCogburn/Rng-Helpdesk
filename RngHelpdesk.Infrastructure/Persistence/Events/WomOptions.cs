namespace RngHelpdesk.Infrastructure.Persistence.Events;

/// <summary>Settings of the Wise Old Man client (section <c>Wom</c>). All optional.</summary>
public sealed class WomOptions
{
    /// <summary>Sent as <c>x-api-key</c>; raises the rate limit.</summary>
    public string ApiKey { get; set; } = "";
    /// <summary>The clan's WOM group. Competitions are linked to it when both group values are set.</summary>
    public long? GroupId { get; set; }
    public string GroupVerificationCode { get; set; } = "";
}

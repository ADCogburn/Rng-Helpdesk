namespace RngHelpdesk.Api.Discord;

/// <summary>Shared secret for the monthly export trigger. Unset disables the endpoint.</summary>
public sealed class ExportOptions
{
    public string TriggerKey { get; set; } = "";
}

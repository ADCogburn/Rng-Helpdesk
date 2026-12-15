namespace RngHelpdesk.Contracts.Dink;

public sealed class GetDinkConfigQuery
{
}

/// <summary>The stored Dink config as raw JSON (<c>{}</c> until one is saved).</summary>
public sealed record GetDinkConfigResponse(string Json);

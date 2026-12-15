namespace RngHelpdesk.Contracts.Dink;

public sealed record SaveDinkConfigCommand(string Json, ulong ActingUserId = 0);

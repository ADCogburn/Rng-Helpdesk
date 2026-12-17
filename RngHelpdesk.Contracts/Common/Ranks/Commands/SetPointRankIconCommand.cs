namespace RngHelpdesk.Contracts.Common.Ranks.Commands;

public sealed record SetPointRankIconCommand(int Id, string? Icon, ulong ActingUserId = 0);

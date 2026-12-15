namespace RngHelpdesk.Contracts.Common.Ranks.Commands;

public sealed record DeletePointRankCommand(int Id, ulong ActingUserId = 0);

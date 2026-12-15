namespace RngHelpdesk.Contracts.Common.Ranks.Commands;

public sealed record AddPointRankCommand(string Name, int PointsRequired, ulong ActingUserId = 0);

namespace RngHelpdesk.Contracts.Common.Ranks.Commands;

public sealed record RenamePointRankCommand(int Id, string Name, ulong ActingUserId = 0);

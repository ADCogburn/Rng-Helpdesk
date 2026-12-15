using RngHelpdesk.Contracts.Common.Ranks;

namespace RngHelpdesk.Contracts.Common.Ranks.Commands;

public sealed record UpdateRankThresholdCommand
(
    RankRef Rank,
    int PointsRequired,
    ulong ActingUserId = 0
);

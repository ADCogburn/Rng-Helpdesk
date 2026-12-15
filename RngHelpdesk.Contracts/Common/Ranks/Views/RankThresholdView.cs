using RngHelpdesk.Contracts.Common.Ranks;

namespace RngHelpdesk.Contracts.Common.Ranks.Views;

public sealed record RankThresholdView(RankRef Rank, int PointsRequired);

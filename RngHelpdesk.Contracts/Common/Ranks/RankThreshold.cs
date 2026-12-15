namespace RngHelpdesk.Contracts.Common.Ranks;

public sealed class RankThreshold
{
    public RankRef Rank { get; }
    public int PointsRequired { get; }

    public bool IsStaff => Rank.IsStaff;

    public RankThreshold(RankRef rank, int pointsRequired)
    {
        Rank = rank;
        PointsRequired = Math.Max(0, pointsRequired);
    }
}

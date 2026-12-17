namespace RngHelpdesk.Infrastructure.Persistence.Contexts;

public sealed class RankThresholdRow
{
    public int Id { get; set; }
    public string Name { get; set; } = default!;
    public int PointsRequired { get; set; }

    /// <summary>Staff-rank rows are promotion guides keyed by their fixed name; point-rank rows are editable.</summary>
    public bool IsStaff { get; set; }

    /// <summary>Preset icon name for a point rank (see RankIcons); null shows the default gem.</summary>
    public string? IconName { get; set; }
}

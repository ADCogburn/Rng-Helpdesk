namespace RngHelpdesk.Api.DTOs;

public sealed class AddPointRankDto
{
    public string Name { get; set; } = string.Empty;
    public int PointsRequired { get; set; }
}

public sealed class SetPointRankIconDto
{
    /// <summary>A name from the curated list; null or blank clears it back to the default gem.</summary>
    public string? Icon { get; set; }
}

public sealed class RenamePointRankDto
{
    public string Name { get; set; } = string.Empty;
}

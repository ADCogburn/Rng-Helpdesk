namespace RngHelpdesk.Api.DTOs;

public sealed class AddPointRankDto
{
    public string Name { get; set; } = string.Empty;
    public int PointsRequired { get; set; }
}

public sealed class RenamePointRankDto
{
    public string Name { get; set; } = string.Empty;
}

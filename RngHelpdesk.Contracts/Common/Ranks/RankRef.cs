using System.Text.Json.Serialization;

namespace RngHelpdesk.Contracts.Common.Ranks;

/// <summary>
/// Identifies a rank on the wire and in read models. A point rank has a stable database id and an
/// editable name and an optional preset icon name (<see cref="RankIcons"/>; null means the default gem); a staff rank has
/// no id (<see cref="Id"/> is null), a fixed name from <see cref="StaffRank"/> and no icon.
/// </summary>
public sealed record RankRef(int? Id, string Name, string? Icon = null)
{
    [JsonIgnore]
    public bool IsStaff => Id is null;

    /// <summary>True when both refer to the same rank: by id for point ranks, by name for staff ranks (a point rank's name can change).</summary>
    public bool IsSameRank(RankRef other) =>
        Id is null ? other.Id is null && Name == other.Name : Id == other.Id;

    public static RankRef Point(int id, string name, string? icon = null) => new(id, name, icon);

    public static RankRef Staff(StaffRank rank) => new(null, rank.ToString());
}

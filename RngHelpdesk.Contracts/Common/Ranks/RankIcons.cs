namespace RngHelpdesk.Contracts.Common.Ranks;

/// <summary>
/// The curated preset icons a point rank can use, by lucide name. Mirrored in
/// <c>web/src/lib/rankIcons.ts</c>; keep the two lists in sync. No icon means the default gem.
/// </summary>
public static class RankIcons
{
    public static readonly IReadOnlyList<string> All =
    [
        "Gem", "Sword", "Swords", "Shield", "ShieldCheck", "Crown", "Pickaxe", "Axe", "Hammer", "Flame",
        "Skull", "Star", "Trophy", "Medal", "Award", "Zap", "Heart", "Leaf", "Anchor", "Compass",
        "Feather", "Moon", "Sun", "Snowflake", "Bird", "Target", "Wand2", "Coins"
    ];

    public static bool IsValid(string name) => All.Contains(name, StringComparer.Ordinal);
}

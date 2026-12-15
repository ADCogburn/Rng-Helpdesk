namespace RngHelpdesk.Infrastructure.Persistence.Contexts;

/// <summary>The single current Dink config document (always <see cref="Id"/> 1).</summary>
public sealed class DinkConfigRow
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;
    public string Json { get; set; } = default!;
    public DateTime UpdatedUtc { get; set; }
    public long UpdatedBy { get; set; }
}

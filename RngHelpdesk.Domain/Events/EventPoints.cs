using RngHelpdesk.Domain.Common;

namespace RngHelpdesk.Domain.Events;

/// <summary>Points an event pays: everyone who qualifies gets <c>Participation</c>, the top three places add a bonus.</summary>
public sealed record EventPoints(int Participation, int Third, int Second, int First)
{
    public const int Maximum = 10_000;

    public static EventPoints Default { get; } = new(10, 10, 20, 30);

    public void Validate()
    {
        foreach (var value in new[] { Participation, Third, Second, First })
        {
            if (value < 0 || value > Maximum)
                throw new DomainException($"Event points must be between 0 and {Maximum}.");
        }
    }

    public int BonusFor(int place) => place switch
    {
        1 => First,
        2 => Second,
        3 => Third,
        _ => 0
    };
}

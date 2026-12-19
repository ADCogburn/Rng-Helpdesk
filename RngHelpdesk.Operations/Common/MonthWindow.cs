namespace RngHelpdesk.Operations.Common;

/// <summary>The calendar month (UTC) containing an instant: [Start, End).</summary>
public readonly record struct MonthWindow(DateTimeOffset Start, DateTimeOffset End)
{
    public static MonthWindow Of(DateTimeOffset now)
    {
        var start = new DateTimeOffset(now.UtcDateTime.Year, now.UtcDateTime.Month, 1, 0, 0, 0, TimeSpan.Zero);
        return new MonthWindow(start, start.AddMonths(1));
    }
}

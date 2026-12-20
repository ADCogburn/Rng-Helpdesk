using System.Globalization;
using System.Text;
using RngHelpdesk.Contracts.Common;
using RngHelpdesk.Contracts.Events;
using RngHelpdesk.Contracts.Public;
using RngHelpdesk.Domain.Events;
using RngHelpdesk.Operations.Common;

namespace RngHelpdesk.Operations.Newsletters;

/// <summary>
/// Writes a month's default newsletter as markdown: the clan events completed that month, then the same clog, loot and death
/// boards as the landing page's highlights, computed for that month. Empty boards are left out. Staff own the text afterwards.
/// </summary>
public sealed class NewsletterDraftBuilder(
    IClanEventStore events,
    IQueryHandler<GetPublicClogHiscoresQuery, GetPublicClogHiscoresResponse> clogs,
    IQueryHandler<GetPublicLootHiscoresQuery, GetPublicLootHiscoresResponse> loot,
    IQueryHandler<GetPublicDeathHiscoresQuery, GetPublicDeathHiscoresResponse> deaths)
{
    public static string TitleFor(MonthWindow month) => $"RNG Helpdesk News, {month.Start.ToString("MMMM yyyy", CultureInfo.InvariantCulture)}";

    public async Task<(string Title, string Body)> BuildAsync(MonthWindow month, CancellationToken ct = default)
    {
        var text = new StringBuilder();
        text.Append("# Highlights from ").Append(month.Start.ToString("MMMM, yyyy", CultureInfo.InvariantCulture)).Append("\n\n");
        var sections = 0;

        var completed = (await events.ListAsync(ct))
            .Where(e => e.Status == EventStatus.Completed && e.EndUtc >= month.Start && e.EndUtc < month.End)
            .OrderBy(e => e.EndUtc).ToList();

        if (completed.Count > 0)
        {
            Section(text, "Events");
            foreach (var e in completed)
                text.Append("- **").Append(e.Name).Append("** (").Append(Label(e.Category)).Append(")\n");
            sections++;
        }

        var clogEntries = (await clogs.Handle(new GetPublicClogHiscoresQuery { Month = month.Start }, ct)).Value?.Entries ?? [];
        if (clogEntries.Count > 0)
        {
            Section(text, "Top clogs");
            for (var i = 0; i < clogEntries.Count; i++)
            {
                var c = clogEntries[i];
                text.Append(i + 1).Append(". **").Append(c.RunescapeUsername).Append("** - ").Append(c.ItemName)
                    .Append(" (").Append(c.CompletionPercent.ToString("0.##", CultureInfo.InvariantCulture)).Append("%)\n");
            }
            sections++;
        }

        var lootEntries = (await loot.Handle(new GetPublicLootHiscoresQuery { Month = month.Start }, ct)).Value?.Entries ?? [];
        if (lootEntries.Count > 0)
        {
            Section(text, "Biggest loot");
            for (var i = 0; i < lootEntries.Count; i++)
            {
                var d = lootEntries[i];
                var stack = d.Quantity * d.PriceEach;
                text.Append(i + 1).Append(". **").Append(d.RunescapeUsername).Append("** - ")
                    .Append(d.Quantity > 1 ? $"{d.Quantity:N0} x {d.ItemName}" : d.ItemName)
                    .Append(", ").Append((stack / 1_000_000.0).ToString("#,0.#", CultureInfo.InvariantCulture)).Append("M gp\n");
            }
            sections++;
        }

        var deathEntries = (await deaths.Handle(new GetPublicDeathHiscoresQuery { Month = month.Start }, ct)).Value?.Entries ?? [];
        if (deathEntries.Count > 0)
        {
            Section(text, "Deaths");
            for (var i = 0; i < deathEntries.Count; i++)
            {
                var d = deathEntries[i];
                text.Append(i + 1).Append(". **").Append(d.RunescapeUsername).Append("** - ").Append(d.Deaths)
                    .Append(d.Deaths == 1 ? " death" : " deaths");
                if (d.TopKiller is { } k)
                    text.Append(", most often to ").Append(k.Name);
                text.Append('\n');
            }
            sections++;
        }

        if (sections == 0)
            text.Append("A quiet month. Nothing to report.\n");

        return (TitleFor(month), text.ToString().TrimEnd());
    }

    private static void Section(StringBuilder text, string heading)
    {
        if (text[^1] == '\n' && text.Length > 1 && text[^2] != '\n')
            text.Append('\n');
        text.Append("## ").Append(heading).Append('\n');
    }

    private static string Label(EventCategory category) => category switch
    {
        EventCategory.XpRace => "XP race",
        _ => category.ToString()
    };
}

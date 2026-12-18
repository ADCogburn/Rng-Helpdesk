using System.Text;
using RngHelpdesk.Contracts.Security;
using RngHelpdesk.Infrastructure.Users;

namespace RngHelpdesk.Api.Discord;

/// <summary>Builds the members export: one row per member, highest points first, as UTF-8 with a BOM so Excel opens it cleanly.</summary>
public static class MembersCsv
{
    public const string Header = "DiscordId,RunescapeNames,Role,Rank,Points,Active";

    public static string FileName(DateTimeOffset now) => $"rnghelpdesk-members-{now:yyyy-MM-dd}.csv";

    public static byte[] Build(IEnumerable<UserSummaryReadModel> members)
    {
        var text = new StringBuilder(Header).Append("\r\n");
        foreach (var m in members.OrderByDescending(m => m.ClanPoints).ThenBy(m => m.UserId))
        {
            // Discord ids are text so Excel does not round them; Site Administrator shows as Administrator.
            text.Append(string.Join(',',
                    Cell("=\"" + m.UserId + "\"", escape: false),
                    Cell(string.Join("; ", m.RunescapeAccounts.Select(a => a.Username))),
                    Cell(m.AppRole.VisibleTo(AppRole.Member).ToString()),
                    Cell(m.Rank.Name),
                    m.ClanPoints.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    m.IsActive ? "true" : "false"))
                .Append("\r\n");
        }

        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetPreamble()
            .Concat(Encoding.UTF8.GetBytes(text.ToString())).ToArray();
    }

    private static string Cell(string value, bool escape = true)
    {
        // A leading = + - or @ would run as a formula in Excel.
        if (escape && value.Length > 0 && "=+-@".Contains(value[0]))
            value = "'" + value;
        return value.IndexOfAny([',', '"', '\r', '\n']) >= 0 ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;
    }
}

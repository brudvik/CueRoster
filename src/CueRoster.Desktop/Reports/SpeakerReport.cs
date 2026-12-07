using System.Globalization;
using CueRoster.Application.Queries;
using CueRoster.Application.Reports;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.Reports;

/// <summary>
/// Builds the speaker's script of a zone: under every team what to say (the
/// speaker's text), the category, the club and the music, and the breaks
/// with who comes on after them.
/// </summary>
public static class SpeakerReport
{
    /// <summary>Builds the script.</summary>
    /// <param name="document">The event's name and date.</param>
    /// <param name="view">The zone's program.</param>
    /// <param name="schedule">The zone's planned times.</param>
    /// <param name="now">The time of printing.</param>
    /// <returns>The report.</returns>
    public static Report Build(DocumentState document, RunOrderView view, ScheduleView schedule, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(schedule);

        var items = new List<ScriptItem>();
        var number = 0;
        for (var i = 0; i < view.Lines.Count; i++)
        {
            var line = view.Lines[i];
            if (line.Entry is not { } entry)
            {
                var label = line.BreakLabel ?? Localizer.Get("Program_Break");
                var time = ReportParts.BreakTime(schedule, line);
                var after = view.Lines.Skip(i + 1).Select(l => l.Entry).FirstOrDefault(e => e is not null);
                items.Add(new ScriptItem(time, label, $"{label} {time}".Trim())
                {
                    IsBreak = true,
                    Text = after is null ? null : Localizer.Format("Report_AfterBreak", after.TeamName),
                });
                continue;
            }

            number++;
            var planned = ReportParts.Planned(schedule, line);
            var badge = Localizer.Format("Report_Number", number.ToString(CultureInfo.CurrentCulture));
            items.Add(new ScriptItem(planned, entry.TeamName, Summary(badge, entry.TeamName, planned))
            {
                Badge = badge,
                Detail = ReportParts.CategoryAndClub(entry),
                Text = entry.Announcement,
                Music = entry.Tracks.Count == 0
                    ? null
                    : $"{string.Join(" · ", entry.Tracks.Select(t => t.Title))} — {TimeText.Format(entry.TotalDuration)}",
            });
        }

        var kicker = $"{Localizer.Get("Report_SpeakerScript")} · {view.ZoneName}";
        return new Report(
            ReportParts.Heading(kicker, document.Name, document.Date, view.HallName),
            new ReportScript(items, Localizer.Get("Report_NextPage"), Localizer.Get("Report_Announced")),
            ReportParts.Footer(now));
    }

    private static string Summary(string badge, string team, string planned) =>
        planned.Length == 0 ? $"{badge} · {team}" : Localizer.Format("Report_ScriptSummary", badge, team, planned);
}

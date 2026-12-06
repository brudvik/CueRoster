using System.Globalization;
using CueRoster.Application.Queries;
using CueRoster.Application.Reports;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// The speaker's script: the program of a zone with, under every team, what
// to say: the club, the speaker's text and the music.
public sealed partial class MainViewModel
{
    /// <summary>Gets the command that saves the speaker's script of the shown zone as a PDF.</summary>
    public RelayCommand PrintSpeakerScriptCommand { get; private set; } = null!;

    private async Task PrintSpeakerScriptAsync()
    {
        if (await ZoneToPrintAsync(Localizer.Get("Cmd_SpeakerScript")).ConfigureAwait(true) is not { } zone)
        {
            return;
        }

        var view = await _context.Query(new GetRunOrder(zone)).ConfigureAwait(true);
        var schedule = await _context.Query(new GetSchedule(zone)).ConfigureAwait(true);
        var rows = new List<ReportRow>();
        var number = 0;
        foreach (var line in view.Lines)
        {
            var time = schedule.Find(line.Item)?.Planned is { } planned ? TimeText.FormatClock(planned) : string.Empty;
            if (line.Entry is not { } entry)
            {
                rows.Add(new ReportRow([string.Empty, time, line.BreakLabel ?? Localizer.Get("Program_Break"), string.Empty, string.Empty], RowStyle.Muted));
                continue;
            }

            number++;
            rows.Add(new ReportRow(
                [number.ToString(CultureInfo.CurrentCulture), time, entry.TeamName, entry.Title, entry.Category ?? string.Empty],
                RowStyle.Normal,
                SpeakerNote(entry)));
        }

        var report = new Report(
            $"{Localizer.Get("Report_SpeakerScript")} – {view.HallName} · {view.ZoneName}",
            Subtitle(),
            [
                new("#", 0.5, ColumnAlign.Right), new(Localizer.Get("Report_Time"), 0.9), new(Localizer.Get("Report_Team"), 3.2),
                new(Localizer.Get("Report_Entry"), 3.2), new(Localizer.Get("Report_Category"), 1.6),
            ],
            rows,
            Footer());
        await SaveReportAsync(report, $"{_document.Name} - {view.ZoneName} - {Localizer.Get("Report_SpeakerScript")}", allowCsv: false)
            .ConfigureAwait(true);
    }

    /// <summary>What to say about an entry: its club, the speaker's text and the music titles.</summary>
    private static string? SpeakerNote(EntryView entry)
    {
        var parts = new List<string>();
        if (entry.Club is { Length: > 0 } club && club != entry.TeamName)
        {
            parts.Add(Localizer.Format("Report_Club", club));
        }

        if (entry.Announcement is { } text)
        {
            parts.Add(text);
        }

        if (entry.Tracks.Count > 0)
        {
            parts.Add(Localizer.Format("Report_MusicTitles", string.Join(", ", entry.Tracks.Select(t => t.Title))));
        }

        return parts.Count == 0 ? null : string.Join("\n", parts);
    }
}

using System.Globalization;
using CueRoster.Application.Queries;
using CueRoster.Application.Reports;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain.Scheduling;

namespace CueRoster.Desktop.Reports;

/// <summary>
/// Builds a zone's printed program, in two versions: one for the audience
/// (when each team is on) and one for the judges, which adds the maximum
/// times and marks music that is too long.
/// </summary>
public static class ProgramReport
{
    /// <summary>Builds the program.</summary>
    /// <param name="document">The event's name and date.</param>
    /// <param name="view">The zone's program.</param>
    /// <param name="schedule">The zone's planned times.</param>
    /// <param name="forJudges">Whether to build the judges' version.</param>
    /// <param name="now">The time of printing.</param>
    /// <returns>The report.</returns>
    public static Report Build(DocumentState document, RunOrderView view, ScheduleView schedule, bool forJudges, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(view);
        ArgumentNullException.ThrowIfNull(schedule);

        var planned = schedule.IsPlanned;
        var rows = new List<ReportRow>();
        var number = 0;
        var overrun = false;
        foreach (var line in view.Lines)
        {
            if (line.Kind == ProgramItemKind.Break || line.Entry is not { } entry)
            {
                rows.Add(ReportRow.Break(ReportParts.BreakTime(schedule, line), line.BreakLabel ?? Localizer.Get("Program_Break")));
                continue;
            }

            number++;
            var warn = forJudges && entry.Overrun is not null;
            overrun |= warn;
            var cells = new List<string> { number.ToString(CultureInfo.CurrentCulture) };
            var details = new List<string?> { null };
            if (planned)
            {
                cells.Add(ReportParts.Planned(schedule, line));
                details.Add(null);
            }

            cells.AddRange([entry.TeamName, entry.Title, entry.Category ?? string.Empty, TimeText.Format(entry.TotalDuration)]);
            details.AddRange([ReportParts.Club(entry), null, null, null]);
            if (forJudges)
            {
                cells.Add(entry.MaxDuration is { } max ? TimeText.Format(max) : string.Empty);
                details.Add(null);
            }

            rows.Add(new ReportRow(cells, warn ? RowStyle.Warning : RowStyle.Normal) { Details = details });
        }

        var kicker = $"{Localizer.Get(forJudges ? "Report_JuryProgram" : "Report_Program")} · {view.ZoneName}";
        return new Report(
            ReportParts.Heading(kicker, document.Name, document.Date, view.HallName),
            new ReportTable(Columns(planned, forJudges), rows),
            ReportParts.Footer(now))
        {
            Stats = Stats(view, schedule, number),
            Legend = overrun ? Localizer.Get("Report_LegendOverrun") : null,
        };
    }

    private static List<ReportColumn> Columns(bool planned, bool forJudges)
    {
        var columns = new List<ReportColumn> { new("#", 0.45, ColumnAlign.Right, ColumnStyle.Number) };
        if (planned)
        {
            columns.Add(new(Localizer.Get("Report_Clock"), 0.75, Style: ColumnStyle.Muted));
        }

        columns.AddRange(
        [
            new(Localizer.Get("Report_TeamAndClub"), 3.1, Style: ColumnStyle.Strong, DetailsHeader: Localizer.Get("Report_Club")),
            new(Localizer.Get("Report_Entry"), 2.2),
            new(Localizer.Get("Report_Category"), 1.8, Style: ColumnStyle.Tag),
            new(Localizer.Get("Report_Music"), 0.95, ColumnAlign.Right),
        ]);
        if (forJudges)
        {
            columns.Add(new(Localizer.Get("Report_MaxTime"), 1.05, ColumnAlign.Right, MarksWarning: true));
        }

        return columns;
    }

    private static List<ReportStat> Stats(RunOrderView view, ScheduleView schedule, int entries)
    {
        var stats = new List<ReportStat> { new(Localizer.Get("Report_StatEntries"), entries.ToString(CultureInfo.CurrentCulture)) };
        if (schedule.StartTime is { } start)
        {
            stats.Add(new(Localizer.Get("Report_StatStart"), TimeText.FormatClock(start)));
        }

        var breaks = view.Lines.Where(l => l.Kind == ProgramItemKind.Break).ToList();
        if (breaks.Count == 1 && ReportParts.BreakTime(schedule, breaks[0]) is { Length: > 0 } time)
        {
            stats.Add(new(Localizer.Get("Report_StatBreak"), time));
        }
        else if (breaks.Count > 0)
        {
            stats.Add(new(Localizer.Get("Report_StatBreaks"), breaks.Count.ToString(CultureInfo.CurrentCulture)));
        }

        if (ReportParts.PlannedEnd(schedule, view.Lines) is { } end)
        {
            stats.Add(new(Localizer.Get("Report_StatEnd"), TimeText.FormatClock(end)));
        }

        return stats;
    }
}

using System.Globalization;
using CueRoster.Application.Queries;
using CueRoster.Application.Reports;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.Reports;

/// <summary>
/// Builds the time report of a zone: how long every entry's music actually
/// played, against its maximum time, as evidence when a time penalty is
/// questioned, with lines for the sound operator and the head judge to sign.
/// </summary>
public static class TimeReportBuilder
{
    /// <summary>Builds the report.</summary>
    /// <param name="document">The event's name, date and operator.</param>
    /// <param name="view">The zone's played times.</param>
    /// <param name="now">The time of printing.</param>
    /// <returns>The report.</returns>
    public static Report Build(DocumentState document, TimeReportView view, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(view);

        var rows = view.Lines.Select(line => new ReportRow(
            [
                line.Number.ToString(CultureInfo.CurrentCulture), line.Team, line.Category ?? string.Empty,
                line.StartedAt is { } at ? at.ToString("HH:mm:ss", CultureInfo.InvariantCulture) : "–",
                line.Played is { } played ? TimeText.FormatPrecise(played) : Localizer.Get("Report_NotPlayed"),
                TimeText.Format(line.MaxDuration),
                line.Overrun is { } over ? $"+{TimeText.FormatPrecise(over)}" : string.Empty,
            ],
            line.Overrun is not null ? RowStyle.Warning : line.Played is null ? RowStyle.Muted : RowStyle.Normal)
        {
            Details = [null, line.Entry, null, null, null, null, null],
        }).ToList();

        var operatorName = document.OperatorName;
        var sound = string.IsNullOrWhiteSpace(operatorName)
            ? Localizer.Get("Report_SignSound")
            : $"{Localizer.Get("Report_SignSound")} · {operatorName}";
        var kicker = $"{Localizer.Get("Report_TimeReport")} · {view.ZoneName}";
        return new Report(
            ReportParts.Heading(kicker, document.Name, document.Date, view.HallName),
            new ReportTable(
                [
                    new("#", 0.45, ColumnAlign.Right, ColumnStyle.Number),
                    new(Localizer.Get("Report_TeamAndEntry"), 3.4, Style: ColumnStyle.Strong, DetailsHeader: Localizer.Get("Report_Entry")),
                    new(Localizer.Get("Report_Category"), 1.5),
                    new(Localizer.Get("Report_Started"), 1.05),
                    new(Localizer.Get("Report_Played"), 1.05, ColumnAlign.Right, MarksWarning: true),
                    new(Localizer.Get("Report_MaxTime"), 0.9, ColumnAlign.Right),
                    new(Localizer.Get("Report_Over"), 1.1, ColumnAlign.Right, MarksWarning: true),
                ],
                rows),
            ReportParts.Footer(now))
        {
            Stats = Stats(view),
            Notice = Localizer.Get("Report_TimeReportNote"),
            Signatures = [sound, Localizer.Get("Report_SignJury")],
        };
    }

    private static List<ReportStat> Stats(TimeReportView view)
    {
        var played = view.Lines.Where(l => l.Played is not null).ToList();
        var over = view.Lines.Count(l => l.Overrun is not null);
        var stats = new List<ReportStat>
        {
            new(Localizer.Get("Report_StatPlayed"), Localizer.Format("Report_PlayedOf", played.Count, view.Lines.Count)),
            new(Localizer.Get("Report_StatOver"), over.ToString(CultureInfo.CurrentCulture), Warning: over > 0),
        };

        var starts = played.Where(l => l.StartedAt is not null).ToList();
        if (starts.Count > 0)
        {
            var first = starts.Min(l => l.StartedAt!.Value);
            var last = starts.Max(l => l.StartedAt!.Value + l.Played!.Value);
            stats.Add(new(Localizer.Get("Report_StatFirstStart"), first.ToString("HH:mm:ss", CultureInfo.InvariantCulture)));
            stats.Add(new(Localizer.Get("Report_StatLastStop"), last.ToString("HH:mm:ss", CultureInfo.InvariantCulture)));
        }

        return stats;
    }
}

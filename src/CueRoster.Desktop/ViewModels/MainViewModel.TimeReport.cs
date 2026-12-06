using System.Globalization;
using CueRoster.Application.Reports;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// The time report: how long every entry's music actually played, against its
// maximum time, as evidence when a time penalty is questioned.
public sealed partial class MainViewModel
{
    /// <summary>Gets the command that saves the time report of the shown zone as PDF or CSV.</summary>
    public RelayCommand PrintTimeReportCommand { get; private set; } = null!;

    private async Task PrintTimeReportAsync()
    {
        if (await ZoneToPrintAsync(Localizer.Get("Cmd_TimeReport")).ConfigureAwait(true) is not { } zone)
        {
            return;
        }

        var view = await _context.Query(new GetTimeReport(zone)).ConfigureAwait(true);
        var rows = view.Lines.Select(line => new ReportRow(
            [
                line.Number.ToString(CultureInfo.CurrentCulture), line.Team, line.Entry, line.Category ?? string.Empty,
                line.StartedAt is { } at ? at.ToString("HH:mm:ss", CultureInfo.InvariantCulture) : string.Empty,
                line.Played is { } played ? TimeText.FormatPrecise(played) : Localizer.Get("Report_NotPlayed"),
                TimeText.Format(line.MaxDuration),
                line.Overrun is { } over ? $"+{TimeText.FormatPrecise(over)}" : string.Empty,
            ],
            line.Overrun is not null ? RowStyle.Warning : line.Played is null ? RowStyle.Muted : RowStyle.Normal)).ToList();

        var report = new Report(
            $"{Localizer.Get("Report_TimeReport")} – {view.HallName} · {view.ZoneName}",
            Subtitle(),
            [
                new("#", 0.5, ColumnAlign.Right), new(Localizer.Get("Report_Team"), 2.6), new(Localizer.Get("Report_Entry"), 2.4),
                new(Localizer.Get("Report_Category"), 1.3), new(Localizer.Get("Report_Started"), 1.1),
                new(Localizer.Get("Report_Played"), 1.1, ColumnAlign.Right), new(Localizer.Get("Report_MaxTime"), 1, ColumnAlign.Right),
                new(Localizer.Get("Report_Over"), 1, ColumnAlign.Right),
            ],
            rows,
            $"{Localizer.Get("Report_TimeReportNote")} {Footer()}");
        await SaveReportAsync(report, $"{_document.Name} - {view.ZoneName} - {Localizer.Get("Report_TimeReport")}", allowCsv: true)
            .ConfigureAwait(true);
    }
}

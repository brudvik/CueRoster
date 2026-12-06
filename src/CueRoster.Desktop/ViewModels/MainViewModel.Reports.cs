using System.Globalization;
using CueRoster.Application.Queries;
using CueRoster.Application.Reports;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain.Scheduling;

namespace CueRoster.Desktop.ViewModels;

// Printing the program and exporting the change log.
public sealed partial class MainViewModel
{
    /// <summary>Gets the command that saves the shown zone's program as a PDF.</summary>
    public RelayCommand PrintProgramCommand { get; private set; } = null!;

    /// <summary>Gets the command that saves the change log as PDF or CSV.</summary>
    public RelayCommand ExportChangeLogCommand { get; private set; } = null!;

    /// <summary>
    /// The program of the zone on screen (or the first zone), for the speaker
    /// and the judges: numbered entries with team, category, music and
    /// maximum time; breaks in grey; entries over their maximum time in red.
    /// </summary>
    private async Task PrintProgramAsync()
    {
        if (await ZoneToPrintAsync(Localizer.Get("Cmd_PrintProgram")).ConfigureAwait(true) is not { } shown)
        {
            return;
        }

        var view = await _context.Query(new GetRunOrder(shown)).ConfigureAwait(true);
        var rows = new List<ReportRow>();
        var number = 0;
        foreach (var line in view.Lines)
        {
            if (line.Kind == ProgramItemKind.Break || line.Entry is not { } entry)
            {
                rows.Add(new ReportRow(["", line.BreakLabel ?? Localizer.Get("Program_Break"), "", "", "", ""], RowStyle.Muted));
                continue;
            }

            number++;
            rows.Add(new ReportRow(
                [
                    number.ToString(CultureInfo.CurrentCulture), entry.TeamName, entry.Title, entry.Category ?? string.Empty,
                    TimeText.Format(entry.TotalDuration), entry.MaxDuration is { } max ? TimeText.Format(max) : string.Empty,
                ],
                entry.Overrun is not null ? RowStyle.Warning : RowStyle.Normal));
        }

        var report = new Report(
            $"{Localizer.Get("Report_Program")} – {view.HallName} · {view.ZoneName}",
            Subtitle(),
            [
                new("#", 0.5, ColumnAlign.Right), new(Localizer.Get("Report_Team"), 3), new(Localizer.Get("Report_Entry"), 3.4),
                new(Localizer.Get("Report_Category"), 1.4), new(Localizer.Get("Report_Music"), 1, ColumnAlign.Right),
                new(Localizer.Get("Report_MaxTime"), 1.1, ColumnAlign.Right),
            ],
            rows,
            Footer());
        await SaveReportAsync(report, $"{_document.Name} - {view.ZoneName}", allowCsv: false).ConfigureAwait(true);
    }

    /// <summary>The whole change log, newest first, to answer questions after the event.</summary>
    private async Task ExportChangeLogAsync()
    {
        await ChangeLog.RefreshAsync(HasEvent).ConfigureAwait(true);
        var report = new Report(
            Localizer.Get("Report_ChangeLog"),
            Subtitle(),
            [
                new(Localizer.Get("Report_Time"), 1.3), new(Localizer.Get("Report_Who"), 2), new(Localizer.Get("Report_Zone"), 1.4),
                new(Localizer.Get("Report_Action"), 1.8), new(Localizer.Get("Report_Details"), 4),
            ],
            [.. ChangeLog.Lines.Select(l => new ReportRow([l.Time, l.Who, l.Zone, l.Action, l.Details]))],
            Footer());
        await SaveReportAsync(report, $"{_document.Name} - {Localizer.Get("Report_ChangeLog")}", allowCsv: true).ConfigureAwait(true);
    }

    /// <summary>The zone on screen, or the first zone; tells the user when the event has none.</summary>
    private async Task<Domain.ZoneId?> ZoneToPrintAsync(string title)
    {
        var zone = Program.Zone ?? Navigation.SelectedZone
            ?? (await _context.Query(new GetEventOverview()).ConfigureAwait(true)).Halls.SelectMany(h => h.Zones).Select(z => (Domain.ZoneId?)z.Zone).FirstOrDefault();
        if (zone is null)
        {
            await _context.Ui.ShowMessageAsync(title, Localizer.Get("Nav_NoHalls")).ConfigureAwait(true);
        }

        return zone;
    }

    private async Task SaveReportAsync(Report report, string name, bool allowCsv)
    {
        var path = await _context.Ui.PickReportToSaveAsync(name, allowCsv).ConfigureAwait(true);
        if (path is null)
        {
            return;
        }

        var format = Path.GetExtension(path).Equals(".csv", StringComparison.OrdinalIgnoreCase) ? ReportFormat.Csv : ReportFormat.Pdf;
        await _context.Send(new ExportReport(report, format, path)).ConfigureAwait(true);
        IsBackstageOpen = false;
    }

    private string Subtitle() =>
        _document.Date is { } date
            ? $"{_document.Name} · {date.ToString("D", Localizer.Culture)}"
            : _document.Name ?? string.Empty;

    private static string Footer() =>
        Localizer.Format("Report_Footer", DateTime.Now.ToString("g", Localizer.Culture));
}

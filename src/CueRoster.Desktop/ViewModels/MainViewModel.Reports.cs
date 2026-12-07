using CueRoster.Application.Queries;
using CueRoster.Application.Reports;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.Reports;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// Printing the program (for the audience and for the judges), the speaker's
// script, the time report and the change log. The reports themselves are
// built in the Reports folder; this file asks which zone and where to save.
public sealed partial class MainViewModel
{
    /// <summary>Gets the command that saves the shown zone's program for the audience as a PDF.</summary>
    public RelayCommand PrintProgramCommand { get; private set; } = null!;

    /// <summary>Gets the command that saves the shown zone's program for the judges (with maximum times) as a PDF.</summary>
    public RelayCommand PrintJuryProgramCommand { get; private set; } = null!;

    /// <summary>Gets the command that saves the speaker's script of the shown zone as a PDF.</summary>
    public RelayCommand PrintSpeakerScriptCommand { get; private set; } = null!;

    /// <summary>Gets the command that saves the time report of the shown zone as PDF or CSV.</summary>
    public RelayCommand PrintTimeReportCommand { get; private set; } = null!;

    /// <summary>Gets the command that saves the change log as PDF or CSV.</summary>
    public RelayCommand ExportChangeLogCommand { get; private set; } = null!;

    private Task PrintProgramAsync() => PrintProgramAsync(forJudges: false);

    private Task PrintJuryProgramAsync() => PrintProgramAsync(forJudges: true);

    private async Task PrintProgramAsync(bool forJudges)
    {
        var title = Localizer.Get(forJudges ? "Cmd_PrintJuryProgram" : "Cmd_PrintProgram");
        if (await ZoneToPrintAsync(title).ConfigureAwait(true) is not { } zone)
        {
            return;
        }

        var view = await _context.Query(new GetRunOrder(zone)).ConfigureAwait(true);
        var schedule = await _context.Query(new GetSchedule(zone)).ConfigureAwait(true);
        var report = ProgramReport.Build(_document, view, schedule, forJudges, DateTime.Now);
        var name = Localizer.Get(forJudges ? "Report_JuryProgram" : "Report_Program");
        await SaveReportAsync(report, $"{_document.Name} - {view.ZoneName} - {name}", allowCsv: false).ConfigureAwait(true);
    }

    private async Task PrintSpeakerScriptAsync()
    {
        if (await ZoneToPrintAsync(Localizer.Get("Cmd_SpeakerScript")).ConfigureAwait(true) is not { } zone)
        {
            return;
        }

        var view = await _context.Query(new GetRunOrder(zone)).ConfigureAwait(true);
        var schedule = await _context.Query(new GetSchedule(zone)).ConfigureAwait(true);
        var report = SpeakerReport.Build(_document, view, schedule, DateTime.Now);
        await SaveReportAsync(report, $"{_document.Name} - {view.ZoneName} - {Localizer.Get("Report_SpeakerScript")}", allowCsv: false)
            .ConfigureAwait(true);
    }

    private async Task PrintTimeReportAsync()
    {
        if (await ZoneToPrintAsync(Localizer.Get("Cmd_TimeReport")).ConfigureAwait(true) is not { } zone)
        {
            return;
        }

        var view = await _context.Query(new GetTimeReport(zone)).ConfigureAwait(true);
        var report = TimeReportBuilder.Build(_document, view, DateTime.Now);
        await SaveReportAsync(report, $"{_document.Name} - {view.ZoneName} - {Localizer.Get("Report_TimeReport")}", allowCsv: true)
            .ConfigureAwait(true);
    }

    /// <summary>The whole change log, newest first, to answer questions after the event.</summary>
    private async Task ExportChangeLogAsync()
    {
        await ChangeLog.RefreshAsync(HasEvent).ConfigureAwait(true);
        var table = new ReportTable(
            [
                new(Localizer.Get("Report_Time"), 1.3, Style: ColumnStyle.Muted), new(Localizer.Get("Report_Who"), 2, Style: ColumnStyle.Strong),
                new(Localizer.Get("Report_Zone"), 1.4), new(Localizer.Get("Report_Action"), 1.8), new(Localizer.Get("Report_Details"), 4),
            ],
            [.. ChangeLog.Lines.Select(l => new ReportRow([l.Time, l.Who, l.Zone, l.Action, l.Details]))]);
        var report = new Report(
            ReportParts.Heading(Localizer.Get("Report_ChangeLog"), _document.Name, _document.Date, hall: null),
            table,
            ReportParts.Footer(DateTime.Now));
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
}

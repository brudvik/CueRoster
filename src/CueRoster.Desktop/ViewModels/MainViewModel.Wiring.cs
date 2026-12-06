using CueRoster.Application.Queries;
using CueRoster.Application.Scheduling;
using CueRoster.Desktop.Localization;
using CueRoster.Domain;

namespace CueRoster.Desktop.ViewModels;

// What one page does for another: the check page and the program page add
// music through the Teams page, and a problem found opens the page where it
// can be fixed. The pages do not know each other; the main window joins them.
public sealed partial class MainViewModel
{
    private void WirePages()
    {
        Program.AddMusic = entry => Teams.AddMusicAsync(entry);
        Check.Actions = new CheckActions(
            AddMusic: entry => Teams.AddMusicAsync(entry),
            ShowEntry: ShowEntryAsync,
            ShowZone: zone =>
            {
                Navigation.SelectZone(zone);
                return Task.CompletedTask;
            },
            Schedule: ScheduleFromCheckAsync);
    }

    private async Task ShowEntryAsync(EntryId entry)
    {
        CurrentPage = Page.Teams;
        RibbonTab = TeamsRibbonTab;
        await Teams.ShowEntryAsync(entry).ConfigureAwait(true);
    }

    /// <summary>Adds an entry to the program shown, or else the one this computer plays.</summary>
    private Task<bool> ScheduleFromCheckAsync(EntryId entry) => _context.RunAsync(async () =>
    {
        var zone = Program.Zone ?? (await _context.Query(new GetPlaybackStatus()).ConfigureAwait(true)).Zone;
        if (zone is null)
        {
            await _context.Ui.ShowMessageAsync(Localizer.Get("Cmd_Schedule"), Localizer.Get("Program_NoZone")).ConfigureAwait(true);
            return;
        }

        await _context.Send(new ScheduleEntry(zone.Value, entry, null)).ConfigureAwait(true);
    });
}

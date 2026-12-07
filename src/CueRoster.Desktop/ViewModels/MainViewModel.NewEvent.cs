using CueRoster.Application.Events;
using CueRoster.Application.Playback;
using CueRoster.Application.Settings;
using CueRoster.Application.Venues;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// Making a new event ready to fill in. An empty event left a first-time
// operator to find out about halls and zones before anything else worked, so
// the hall and its floors are made at once from the new-event dialog.
public sealed partial class MainViewModel
{
    /// <summary>The position of the Teams tab on the ribbon.</summary>
    private const int TeamsRibbonTab = 2;

    private async Task CreateEventAsync(NewEventChoice choice)
    {
        if (choice.Template is { } template)
        {
            await CreateEventFromAsync(choice, template).ConfigureAwait(true);
            return;
        }

        Domain.ZoneId? first = null;
        await BuildEventAsync(async () =>
        {
            await _context.Send(new CreateEvent(choice.Name, choice.Date)).ConfigureAwait(true);
            var hall = await _context.Send(new AddHall(choice.Hall)).ConfigureAwait(true);
            for (var floor = 1; floor <= choice.Floors; floor++)
            {
                var zone = await _context.Send(new AddZone(hall, Localizer.Format("NewEvent_FloorName", floor))).ConfigureAwait(true);
                first ??= zone;
            }

            // This computer plays the first floor until told otherwise. Choosing
            // it now also remembers it, so opening the event does not ask.
            return first;
        }).ConfigureAwait(true);

        IsBackstageOpen = false;
        RibbonTab = TeamsRibbonTab; // the first step is entering the teams
        await RefreshAllAsync().ConfigureAwait(true);
        Navigation.SelectZone(first!.Value);
    }

    // The halls and floors come from the earlier event, complete in one step,
    // so getting the machine ready asks which floor, as when opening a file.
    private async Task CreateEventFromAsync(NewEventChoice choice, string template)
    {
        await _context.Send(new CreateEventFrom(template, choice.Name, choice.Date, choice.KeepTeams)).ConfigureAwait(true);
        await _context.Send(new RememberEventNames()).ConfigureAwait(true);
        IsBackstageOpen = false;
        RibbonTab = TeamsRibbonTab;
        await RefreshAllAsync().ConfigureAwait(true);
    }
}

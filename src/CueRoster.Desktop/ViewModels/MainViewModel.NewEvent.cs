using CueRoster.Application.Events;
using CueRoster.Application.Playback;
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
        await _context.Send(new CreateEvent(choice.Name, choice.Date)).ConfigureAwait(true);
        var hall = await _context.Send(new AddHall(choice.Hall)).ConfigureAwait(true);
        Domain.ZoneId? first = null;
        for (var floor = 1; floor <= choice.Floors; floor++)
        {
            var zone = await _context.Send(new AddZone(hall, Localizer.Format("NewEvent_FloorName", floor))).ConfigureAwait(true);
            first ??= zone;
        }

        // This computer plays the first floor until told otherwise. Choosing
        // it now also remembers it, so opening the event does not ask.
        await _context.Send(new SelectPlaybackZone(first!.Value)).ConfigureAwait(true);
        IsBackstageOpen = false;
        RibbonTab = TeamsRibbonTab; // the first step is entering the teams
        await RefreshAllAsync().ConfigureAwait(true);
        Navigation.SelectZone(first.Value);
    }
}

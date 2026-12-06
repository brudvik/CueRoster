using CueRoster.Application.Events;
using CueRoster.Application.Music;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Application.Settings;
using CueRoster.Desktop.Localization;
using CueRoster.Domain;

namespace CueRoster.Desktop.ViewModels;

// Getting this computer ready when an event opens: operator and zone.
public sealed partial class MainViewModel
{
    /// <summary>
    /// After an event opens: take the operator's name from this computer's
    /// settings and choose the zone it runs. A zone remembered for this event
    /// is used again; an event with one zone needs no question; otherwise the
    /// user is asked. Both are logged, so the log shows who took over where.
    /// </summary>
    private async Task PrepareMachineAsync()
    {
        var settings = await _context.Query(new GetMachineSettings()).ConfigureAwait(true);
        var overview = await _context.Query(new GetEventOverview()).ConfigureAwait(true);
        var zones = overview.Halls
            .SelectMany(h => h.Zones.Select(z => (z.Zone, Name: $"{h.Name} · {z.Name}")))
            .ToList();

        ZoneId? zone = null;
        if (_document.Event is { } evt && settings.ZoneByEvent.TryGetValue(evt, out var remembered)
            && zones.Exists(z => z.Zone == remembered))
        {
            zone = remembered;
        }
        else if (zones.Count == 1)
        {
            zone = zones[0].Zone;
        }
        else if (zones.Count > 1)
        {
            var choice = await _context.Ui.ChooseAsync(
                Localizer.Get("Playback_Zone"), Localizer.Get("Open_ChooseZone"), zones.Select(z => z.Name).ToList())
                .ConfigureAwait(true);
            zone = choice is { } index ? zones[index].Zone : null;
        }

        var name = settings.OperatorName ?? _document.OperatorName;
        await _context.RunAsync(async () =>
        {
            await _context.Send(new SetOperator(name, zone)).ConfigureAwait(true);
            if (zone is not null)
            {
                await _context.Send(new SelectPlaybackZone(zone)).ConfigureAwait(true);
            }
        }).ConfigureAwait(true);

        if (zone is { } shown)
        {
            Navigation.SelectZone(shown);
        }

        // Music from files made before loudness was measured is measured now,
        // in the background; the show does not wait for it.
        _ = _context.RunAsync(async () =>
        {
            var results = await _context.Query(new MeasureMissingLoudness()).ConfigureAwait(true);
            if (results.Count > 0)
            {
                await _context.Send(new ApplyLoudness(results)).ConfigureAwait(true);
            }
        });
    }
}

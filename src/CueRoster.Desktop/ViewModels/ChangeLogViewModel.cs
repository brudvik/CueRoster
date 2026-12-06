using System.Collections.ObjectModel;
using CueRoster.Application.Queries;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

/// <summary>One change in the log, ready to show.</summary>
/// <param name="Time">When, in local time.</param>
/// <param name="Who">Operator and machine.</param>
/// <param name="Zone">The zone the operator ran, or empty.</param>
/// <param name="Action">The translated name of the change.</param>
/// <param name="Details">The change's values (JSON), for answering questions afterwards.</param>
/// <param name="Summary">The values people can read, such as "Fanfare · fanfare.mp3 · 0:08".</param>
public sealed record ChangeLogLine(string Time, string Who, string Zone, string Action, string Details, string Summary);

/// <summary>
/// The change log page: every change to the event, newest first, so the
/// organiser can answer afterwards who changed what during the day.
/// </summary>
/// <param name="context">Dispatcher and dialogs.</param>
public sealed class ChangeLogViewModel(UiContext context) : PageViewModel(context)
{
    /// <summary>Gets the changes, newest first.</summary>
    public ObservableCollection<ChangeLogLine> Lines { get; } = [];

    /// <inheritdoc />
    public override async Task RefreshAsync(bool hasEvent)
    {
        Lines.Clear();
        if (!hasEvent)
        {
            return;
        }

        var overview = await Context.Query(new GetEventOverview()).ConfigureAwait(true);
        var zones = overview.Halls.SelectMany(h => h.Zones).ToDictionary(z => z.Zone, z => z.Name);
        var names = zones.ToDictionary(z => z.Key.Value, z => z.Value);
        foreach (var team in await Context.Query(new GetTeams()).ConfigureAwait(true))
        {
            names[team.Team.Value] = team.Name;
            foreach (var entry in team.Entries.Select(e => e.Entry))
            {
                names[entry.Entry.Value] = $"{team.Name} – {entry.Title}";
                foreach (var track in entry.Tracks)
                {
                    names[track.Track.Value] = track.Title;
                }
            }
        }

        var entries = await Context.Query(new GetChangeLog(null)).ConfigureAwait(true);
        foreach (var entry in entries.Reverse())
        {
            Lines.Add(new ChangeLogLine(
                entry.Timestamp.ToString("g", Localizer.Culture),
                $"{entry.Operator} ({entry.Machine})",
                entry.Zone is { } zone && zones.TryGetValue(zone, out var name) ? name : string.Empty,
                ActionName(entry.Action),
                entry.Details,
                ChangeLogDetails.Summarize(entry.Details, names)));
        }
    }

    /// <summary>
    /// Translates a command name such as <c>ScheduleEntry</c>; unknown names
    /// (from newer versions of CueRoster) are shown as they are.
    /// </summary>
    private static string ActionName(string action)
    {
        var text = Localizer.Get($"Action_{action}");
        return text.StartsWith('[') ? action : text;
    }
}


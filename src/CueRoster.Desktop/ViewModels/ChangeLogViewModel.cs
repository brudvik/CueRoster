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
public sealed record ChangeLogLine(string Time, string Who, string Zone, string Action, string Details);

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
        var entries = await Context.Query(new GetChangeLog(null)).ConfigureAwait(true);
        foreach (var entry in entries.Reverse())
        {
            Lines.Add(new ChangeLogLine(
                entry.Timestamp.ToString("g", Localizer.Culture),
                $"{entry.Operator} ({entry.Machine})",
                entry.Zone is { } zone && zones.TryGetValue(zone, out var name) ? name : string.Empty,
                ActionName(entry.Action),
                entry.Details));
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


using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Domain;

namespace CueRoster.Application.Queries;

/// <summary>Gets a summary of the open event for the navigation pane and the zone picker.</summary>
public sealed record GetEventOverview : IQuery<EventOverview>;

/// <summary>A summary of an event.</summary>
/// <param name="Event">The event's identifier.</param>
/// <param name="Name">The event name.</param>
/// <param name="Date">The (first) day, if known.</param>
/// <param name="Halls">The halls with their zones.</param>
/// <param name="TeamCount">How many teams are registered.</param>
/// <param name="EntryCount">How many entries the teams have.</param>
/// <param name="UnscheduledEntryCount">How many entries are not in any run order yet.</param>
/// <param name="FavoriteCount">How many event favorites there are.</param>
public sealed record EventOverview(
    EventId Event,
    string Name,
    DateOnly? Date,
    IReadOnlyList<HallSummary> Halls,
    int TeamCount,
    int EntryCount,
    int UnscheduledEntryCount,
    int FavoriteCount);

/// <summary>A hall and its zones.</summary>
/// <param name="Hall">The hall's identifier.</param>
/// <param name="Name">The hall name.</param>
/// <param name="Zones">The zones in display order.</param>
public sealed record HallSummary(HallId Hall, string Name, IReadOnlyList<ZoneSummary> Zones);

/// <summary>A zone and the size of its run order.</summary>
/// <param name="Zone">The zone's identifier.</param>
/// <param name="Name">The zone name.</param>
/// <param name="ScheduledEntryCount">How many entries its run order holds.</param>
public sealed record ZoneSummary(ZoneId Zone, string Name, int ScheduledEntryCount);

/// <summary>Handles <see cref="GetEventOverview"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class GetEventOverviewHandler(IEventSession session)
    : EventQueryHandler<GetEventOverview, EventOverview>(session)
{
    /// <inheritdoc />
    protected override EventOverview Read(CompetitionEvent evt, GetEventOverview query)
    {
        var halls = evt.Halls
            .Select(hall => new HallSummary(
                hall.Id,
                hall.Name,
                hall.Zones
                    .Select(zone => new ZoneSummary(
                        zone.Id, zone.Name, evt.GetRunOrder(zone.Id).Items.Count(item => item.EntryId is not null)))
                    .ToList()))
            .ToList();

        var entries = evt.Entries.ToList();
        return new EventOverview(
            evt.Id,
            evt.Name,
            evt.Date,
            halls,
            evt.Teams.Count,
            entries.Count,
            entries.Count(entry => evt.FindScheduledZone(entry.Id) is null),
            evt.Favorites.Count);
    }
}

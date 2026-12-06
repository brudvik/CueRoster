using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Domain;
using CueRoster.Domain.Scheduling;
using CueRoster.Domain.Teams;

namespace CueRoster.Application.Queries;

/// <summary>Gets a zone's run order (program) ready for display and playback.</summary>
/// <param name="Zone">The zone.</param>
public sealed record GetRunOrder(ZoneId Zone) : IQuery<RunOrderView>;

/// <summary>A zone's run order, flattened for the UI.</summary>
/// <param name="Zone">The zone.</param>
/// <param name="ZoneName">The zone's name.</param>
/// <param name="HallName">The name of the hall the zone is in.</param>
/// <param name="Lines">The lines in playing order.</param>
public sealed record RunOrderView(ZoneId Zone, string ZoneName, string HallName, IReadOnlyList<RunOrderLine> Lines);

/// <summary>One line of a run order: an entry with its tracks, or a break.</summary>
/// <param name="Item">The line's identifier.</param>
/// <param name="Kind">Entry or break.</param>
/// <param name="BreakLabel">The text of a break; <see langword="null"/> for entries.</param>
/// <param name="Entry">The entry details; <see langword="null"/> for breaks.</param>
/// <param name="BreakDuration">How long a break lasts, if given.</param>
public sealed record RunOrderLine(ProgramItemId Item, ProgramItemKind Kind, string? BreakLabel, EntryView? Entry, TimeSpan? BreakDuration = null);

/// <summary>An entry as shown in a run order.</summary>
/// <param name="Entry">The entry's identifier.</param>
/// <param name="Team">The team's identifier.</param>
/// <param name="TeamName">The team's name.</param>
/// <param name="Title">The entry title.</param>
/// <param name="Category">The category, if any.</param>
/// <param name="MaxDuration">The maximum time, if any.</param>
/// <param name="TotalDuration">The total playing time of the tracks.</param>
/// <param name="Overrun">How much the tracks exceed the maximum time, if they do.</param>
/// <param name="Tracks">The tracks in playing order.</param>
/// <param name="Club">The team's club, if any.</param>
/// <param name="Announcement">What the speaker says, if written.</param>
/// <param name="Sequence">How the tracks run after GO, or <see langword="null"/> when each needs its own GO.</param>
public sealed record EntryView(
    EntryId Entry,
    TeamId Team,
    string TeamName,
    string Title,
    string? Category,
    TimeSpan? MaxDuration,
    TimeSpan TotalDuration,
    TimeSpan? Overrun,
    IReadOnlyList<TrackView> Tracks,
    string? Club = null,
    string? Announcement = null,
    Domain.Teams.EntrySequence? Sequence = null);

/// <summary>A track as shown in a run order.</summary>
/// <param name="Track">The track's identifier.</param>
/// <param name="Title">The track title.</param>
/// <param name="FileName">The original file name.</param>
/// <param name="ContentHash">The file's SHA-256, used to find the audio for playback.</param>
/// <param name="Start">Where playback starts within the file.</param>
/// <param name="Duration">The time the track plays, after trimming.</param>
/// <param name="FileLength">The length of the whole file, before start and end points.</param>
public sealed record TrackView(
    TrackId Track, string Title, string FileName, string ContentHash, TimeSpan Start, TimeSpan Duration, TimeSpan FileLength = default);

/// <summary>Handles <see cref="GetRunOrder"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class GetRunOrderHandler(IEventSession session) : EventQueryHandler<GetRunOrder, RunOrderView>(session)
{
    /// <inheritdoc />
    protected override RunOrderView Read(CompetitionEvent evt, GetRunOrder query)
    {
        var zone = evt.GetZone(query.Zone);
        var lines = evt.GetRunOrder(query.Zone).Items
            .Select(item => item.Kind == ProgramItemKind.Entry
                ? new RunOrderLine(item.Id, item.Kind, null, ToView(evt, evt.GetEntry(item.EntryId!.Value)))
                : new RunOrderLine(item.Id, item.Kind, item.Label, null, item.Duration))
            .ToList();

        return new RunOrderView(zone.Id, zone.Name, evt.GetHall(zone.HallId).Name, lines);
    }

    /// <summary>Builds the display view of an entry, including its team name and tracks.</summary>
    internal static EntryView ToView(CompetitionEvent evt, Entry entry) =>
        new(
            entry.Id,
            entry.TeamId,
            evt.GetTeam(entry.TeamId).Name,
            entry.Title,
            entry.Category,
            entry.MaxDuration,
            entry.TotalDuration,
            entry.Overrun,
            entry.Tracks
                .Select(track => new TrackView(
                    track.Id, track.Title, track.Asset.FileName, track.Asset.ContentHash,
                    track.Start, track.EffectiveDuration, track.Asset.Duration))
                .ToList(),
            evt.GetTeam(entry.TeamId).Club,
            entry.Announcement,
            entry.Sequence);
}

using System.Text.Json;
using CueRoster.Application.Auditing;
using CueRoster.Application.Messaging;
using CueRoster.Application.Playback;
using CueRoster.Application.Session;
using CueRoster.Domain;
using CueRoster.Domain.Auditing;
using CueRoster.Domain.Scheduling;

namespace CueRoster.Application.Reports;

/// <summary>
/// The played tracks in the change log: one "TrackPlayed" line per track that
/// stopped, so the event file itself proves how long every team's music
/// played, also after a crash (the log is part of the recovery copy).
/// </summary>
public static class PlayedTrackLog
{
    /// <summary>The change log action of a played track.</summary>
    public const string Action = "TrackPlayed";

    /// <summary>Writes the finished tracks to the open event's change log.</summary>
    /// <param name="session">The open event.</param>
    /// <param name="time">The clock.</param>
    /// <param name="played">The tracks, from <see cref="ShowPlayer.TakePlayed"/>.</param>
    public static void Write(IEventSession session, TimeProvider time, IReadOnlyList<PlayedTrack> played)
    {
        ArgumentNullException.ThrowIfNull(played);
        foreach (var track in played)
        {
            var details = JsonSerializer.Serialize(new Record(
                track.Item?.Value, track.Entry.Value, track.Track.Value, track.StartedAt,
                (long)track.Played.TotalMilliseconds, track.MaxDuration is { } max ? (long)max.TotalMilliseconds : null));
            ChangeLogWriter.Append(session, time, Action, details);
        }
    }

    private const double MaxPlayedMs = 24 * 60 * 60 * 1000;

    /// <summary>Reads a played track from a log line.</summary>
    /// <param name="line">The line.</param>
    /// <returns>The track, or <see langword="null"/> for another action or a damaged line.</returns>
    public static (EntryId Entry, TrackId Track, DateTimeOffset StartedAt, TimeSpan Played)? Read(ChangeLogEntry line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (line.Action != Action)
        {
            return null;
        }

        try
        {
            // A track never plays for a day: a larger number is a damaged (or forged) line, and
            // would overflow TimeSpan or the sums in the report.
            return JsonSerializer.Deserialize<Record>(line.Details) is { } r && r.PlayedMs >= 0 && r.PlayedMs <= MaxPlayedMs
                ? (new EntryId(r.Entry), new TrackId(r.Track), r.StartedAt, TimeSpan.FromMilliseconds(r.PlayedMs))
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record Record(Guid? Item, Guid Entry, Guid Track, DateTimeOffset StartedAt, long PlayedMs, long? MaxMs);
}

/// <summary>Reads the time report of a zone: how long every entry's music actually played.</summary>
/// <param name="Zone">The zone.</param>
public sealed record GetTimeReport(ZoneId Zone) : IQuery<TimeReportView>;

/// <summary>The time report of a zone.</summary>
/// <param name="HallName">The hall.</param>
/// <param name="ZoneName">The zone.</param>
/// <param name="Lines">One line per entry, in program order.</param>
public sealed record TimeReportView(string HallName, string ZoneName, IReadOnlyList<TimeReportLine> Lines);

/// <summary>One entry in the time report.</summary>
/// <param name="Number">Its number in the program.</param>
/// <param name="Team">The team.</param>
/// <param name="Entry">The entry title.</param>
/// <param name="Category">The category, if any.</param>
/// <param name="StartedAt">When its music started, or <see langword="null"/> when it has not played.</param>
/// <param name="Played">How long its music played in all, or <see langword="null"/> when it has not played.</param>
/// <param name="MaxDuration">Its maximum time, if any.</param>
public sealed record TimeReportLine(
    int Number, string Team, string Entry, string? Category, DateTimeOffset? StartedAt, TimeSpan? Played, TimeSpan? MaxDuration)
{
    /// <summary>Gets how much the music played over the maximum time, or <see langword="null"/>.</summary>
    public TimeSpan? Overrun => Played is { } played && MaxDuration is { } max && played > max ? played - max : null;
}

/// <summary>
/// Handles <see cref="GetTimeReport"/>. An entry's time is the sum of its
/// tracks; a track played more than once (a restart after the sound went)
/// counts with its last playing only.
/// </summary>
/// <param name="session">The open event.</param>
public sealed class GetTimeReportHandler(IEventSession session) : EventQueryHandler<GetTimeReport, TimeReportView>(session)
{
    /// <inheritdoc />
    protected override TimeReportView Read(CompetitionEvent evt, GetTimeReport query)
    {
        var zone = evt.GetZone(query.Zone);
        var played = evt.ChangeLog.Entries.Select(PlayedTrackLog.Read).OfType<(EntryId Entry, TrackId Track, DateTimeOffset StartedAt, TimeSpan Played)>()
            .GroupBy(p => p.Entry)
            .ToDictionary(g => g.Key, g => g.GroupBy(p => p.Track).Select(t => t.Last()).ToList());
        var lines = new List<TimeReportLine>();
        foreach (var item in evt.GetRunOrder(query.Zone).Items.Where(i => i.Kind == ProgramItemKind.Entry && i.EntryId is not null))
        {
            var entry = evt.GetEntry(item.EntryId!.Value);
            var tracks = played.GetValueOrDefault(entry.Id);
            lines.Add(new TimeReportLine(
                lines.Count + 1, evt.GetTeam(entry.TeamId).Name, entry.Title, entry.Category,
                tracks?.Min(t => t.StartedAt), tracks?.Aggregate(TimeSpan.Zero, (sum, t) => sum + t.Played), entry.MaxDuration));
        }

        return new TimeReportView(evt.GetHall(zone.HallId).Name, zone.Name, lines);
    }
}

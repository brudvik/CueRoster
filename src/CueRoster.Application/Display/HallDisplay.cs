using CueRoster.Application.Messaging;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Application.Session;
using CueRoster.Domain;
using CueRoster.Domain.Scheduling;

namespace CueRoster.Application.Display;

/// <summary>
/// What a screen in the hall shows for one zone: who is on the floor, who is
/// next, who should get ready, and how far behind the plan the zone is.
/// </summary>
/// <remarks>
/// Plain values only, so the same record can be sent to hall screens on other
/// computers on the local network without the event.
/// </remarks>
/// <param name="Zone">The zone's identifier.</param>
/// <param name="EventName">The event's name.</param>
/// <param name="HallName">The hall's name.</param>
/// <param name="ZoneName">The zone's name.</param>
/// <param name="Now">The line on the floor (last started by GO), or <see langword="null"/> before the first.</param>
/// <param name="Upcoming">The next lines in order; the first is next.</param>
/// <param name="Delay">How far behind the plan the zone is (negative when ahead), if times are planned.</param>
/// <param name="Machine">The computer that runs the zone.</param>
public sealed record HallDisplay(
    Guid Zone,
    string EventName,
    string HallName,
    string ZoneName,
    HallDisplayLine? Now,
    IReadOnlyList<HallDisplayLine> Upcoming,
    TimeSpan? Delay,
    string Machine)
{
    /// <summary>
    /// Gets where the player is, for a standby computer that may take over;
    /// <see langword="null"/> from older versions.
    /// </summary>
    public ShowPosition? Position { get; init; }

    /// <summary>
    /// Gets how long is left of the break on the floor (negative when it runs
    /// over), or <see langword="null"/>. Sent as a span, not a time of day, so
    /// another computer's clock does not matter.
    /// </summary>
    public TimeSpan? BreakRemaining { get; init; }

    /// <summary>Gets the team whose music plays in the warm-up area, or <see langword="null"/>.</summary>
    public string? WarmUp { get; init; }

    /// <summary>Gets the program track playing on the floor, or <see langword="null"/> (older versions too).</summary>
    public HallTrack? Playing { get; init; }

    /// <summary>
    /// Gets the text of a text cue point just passed, such as "Welcome the
    /// team from Bergen", shown for <see cref="GetHallDisplayHandler.CaptionTime"/>; otherwise <see langword="null"/>.
    /// </summary>
    public string? Caption { get; init; }
}

/// <summary>The track playing on the floor, for the hall screen.</summary>
/// <param name="Title">The track's title.</param>
/// <param name="Number">Its number in the entry, from 1.</param>
/// <param name="Count">How many tracks the entry has.</param>
/// <param name="Progress">How far it has played, from 0 to 1.</param>
public sealed record HallTrack(string Title, int Number, int Count, double Progress);

/// <summary>One line on a hall screen.</summary>
/// <param name="Title">The team, or the break's text.</param>
/// <param name="Detail">The entry and category; <see langword="null"/> for a break.</param>
/// <param name="IsBreak">Whether the line is a break.</param>
/// <param name="Expected">When it is expected to start, if times are planned.</param>
public sealed record HallDisplayLine(string Title, string? Detail, bool IsBreak, TimeOnly? Expected);

/// <summary>Gets the hall screen of the zone this computer plays; <see langword="null"/> when no zone is played.</summary>
/// <param name="Upcoming">How many lines to list after the one on the floor.</param>
public sealed record GetHallDisplay(int Upcoming = 5) : IQuery<HallDisplay?>;

/// <summary>Handles <see cref="GetHallDisplay"/>.</summary>
/// <param name="session">The open event.</param>
/// <param name="player">Which zone plays, and where in its program it is.</param>
/// <param name="time">The clock.</param>
/// <param name="warmUp">What plays in the warm-up area.</param>
public sealed class GetHallDisplayHandler(IEventSession session, ShowPlayer player, TimeProvider time, WarmUpPlayer warmUp)
    : IQueryHandler<GetHallDisplay, HallDisplay?>
{
    /// <summary>How long a text cue point stays on the hall screen.</summary>
    public static readonly TimeSpan CaptionTime = TimeSpan.FromSeconds(8);

    /// <inheritdoc />
    public Task<HallDisplay?> HandleAsync(GetHallDisplay query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var status = player.GetStatus();
        if (session.Current is not { } evt || status.Zone is not { } zone)
        {
            return Task.FromResult<HallDisplay?>(null);
        }

        var schedule = GetScheduleHandler.Build(evt, zone, status, time.GetLocalNow());
        var items = evt.GetRunOrder(zone).Items;
        HallDisplayLine Line(ProgramItem item) => ToLine(evt, item, schedule.Find(item.Id)?.Expected);

        var next = status.NextItem is { } n ? items.ToList().FindIndex(i => i.Id == n) : -1;
        // The next track of the entry on the floor is not "next" for the hall: the team is.
        var upcoming = next < 0 ? [] : items.Skip(next).Where(i => i.Id != status.CurrentItem)
            .Take(Math.Clamp(query.Upcoming, 1, 20)).Select(Line).ToList();
        var now = items.FirstOrDefault(i => i.Id == status.CurrentItem) is { } current ? Line(current) : null;
        var zoneInfo = evt.GetZone(zone);
        return Task.FromResult<HallDisplay?>(new HallDisplay(
            zone.Value, evt.Name, evt.GetHall(zoneInfo.HallId).Name, zoneInfo.Name, now, upcoming,
            schedule.Delay, session.CurrentOperator.Machine)
        {
            Position = ShowPosition.From(evt, status),
            BreakRemaining = BreakCountdown.From(evt, status, time.GetLocalNow())?.Remaining,
            WarmUp = warmUp.GetStatus() is { IsPlaying: true, Title: { } team } ? team : null,
            Playing = Playing(evt, status),
            Caption = Caption(status, time.GetUtcNow()),
        });
    }

    /// <summary>The latest text cue point of the entry playing, while it is fresh.</summary>
    private string? Caption(PlaybackStatus status, DateTimeOffset now)
    {
        if (status is not { State: PlaybackState.Playing, Entry: { } entry })
        {
            return null;
        }

        var cue = player.GetRecentSignals().LastOrDefault(s =>
            s is { Kind: ShowSignalKind.CuePoint, CueKind: Domain.Teams.CueKind.Text } && s.Entry == entry.Value && now - s.At < CaptionTime);
        return cue is null ? null : cue.Value ?? cue.Label;
    }

    /// <summary>The program track playing (not a favorite or a track played by hand), if any.</summary>
    private static HallTrack? Playing(CompetitionEvent evt, PlaybackStatus status)
    {
        if (status is not { State: PlaybackState.Playing, Source: PlaybackSource.Program, Entry: { } id, Track: { } trackId })
        {
            return null;
        }

        var tracks = evt.GetEntry(id).Tracks.ToList();
        var index = tracks.FindIndex(t => t.Id == trackId);
        var progress = status.Length > TimeSpan.Zero ? Math.Clamp(status.Elapsed / status.Length, 0, 1) : 0;
        return index < 0 ? null : new HallTrack(tracks[index].Title, index + 1, tracks.Count, progress);
    }

    private static HallDisplayLine ToLine(CompetitionEvent evt, ProgramItem item, TimeOnly? expected)
    {
        if (item.EntryId is not { } id)
        {
            return new HallDisplayLine(item.Label ?? string.Empty, null, true, expected);
        }

        var entry = evt.GetEntry(id);
        var detail = entry.Category is { Length: > 0 } category ? $"{entry.Title} · {category}" : entry.Title;
        return new HallDisplayLine(evt.GetTeam(entry.TeamId).Name, detail, false, expected);
    }
}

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
}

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
        var upcoming = next < 0 ? [] : items.Skip(next).Take(Math.Clamp(query.Upcoming, 1, 20)).Select(Line).ToList();
        var now = items.FirstOrDefault(i => i.Id == status.CurrentItem) is { } current ? Line(current) : null;
        var zoneInfo = evt.GetZone(zone);
        return Task.FromResult<HallDisplay?>(new HallDisplay(
            zone.Value, evt.Name, evt.GetHall(zoneInfo.HallId).Name, zoneInfo.Name, now, upcoming,
            schedule.Delay, session.CurrentOperator.Machine)
        {
            Position = ShowPosition.From(evt, status),
            BreakRemaining = BreakCountdown.From(evt, status, time.GetLocalNow())?.Remaining,
            WarmUp = warmUp.GetStatus() is { IsPlaying: true, Title: { } team } ? team : null,
        });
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

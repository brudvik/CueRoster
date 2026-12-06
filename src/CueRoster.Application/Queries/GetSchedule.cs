using CueRoster.Application.Messaging;
using CueRoster.Application.Playback;
using CueRoster.Application.Scheduling;
using CueRoster.Application.Session;
using CueRoster.Domain;

namespace CueRoster.Application.Queries;

/// <summary>Gets a zone's planned times and, while it is played, how far behind it is.</summary>
/// <param name="Zone">The zone.</param>
public sealed record GetSchedule(ZoneId Zone) : IQuery<ScheduleView>;

/// <summary>A zone's schedule.</summary>
/// <param name="Zone">The zone.</param>
/// <param name="StartTime">When the program starts, or <see langword="null"/> when not planned.</param>
/// <param name="Changeover">The time planned between entries.</param>
/// <param name="Lines">The planned and expected start of each line, in program order.</param>
/// <param name="Delay">How far behind the plan the show is (negative when ahead); <see langword="null"/> when unknown.</param>
/// <param name="ExpectedEnd">When the program is expected to end, delay included.</param>
public sealed record ScheduleView(
    ZoneId Zone, TimeOnly? StartTime, TimeSpan Changeover, IReadOnlyList<ScheduledLine> Lines, TimeSpan? Delay, TimeOnly? ExpectedEnd)
{
    /// <summary>Gets whether times are planned for the zone.</summary>
    public bool IsPlanned => StartTime is not null;

    /// <summary>Finds a line's times.</summary>
    /// <param name="item">The line.</param>
    /// <returns>Its times, or <see langword="null"/>.</returns>
    public ScheduledLine? Find(ProgramItemId item) => Lines.FirstOrDefault(l => l.Item == item);
}

/// <summary>When a program line is planned and now expected to start.</summary>
/// <param name="Item">The line.</param>
/// <param name="Planned">The planned start.</param>
/// <param name="Expected">The start expected now, delay included; <see langword="null"/> for lines already played.</param>
public sealed record ScheduledLine(ProgramItemId Item, TimeOnly? Planned, TimeOnly? Expected);

/// <summary>Handles <see cref="GetSchedule"/>.</summary>
/// <param name="session">The open event.</param>
/// <param name="player">Tells which line plays and when it started.</param>
/// <param name="time">The clock.</param>
public sealed class GetScheduleHandler(IEventSession session, ShowPlayer player, TimeProvider time)
    : EventQueryHandler<GetSchedule, ScheduleView>(session)
{
    /// <summary>
    /// The largest delay shown for an event with no date. Beyond it the plan
    /// is almost surely for another day, such as tomorrow morning while the
    /// operator sets up the evening before.
    /// </summary>
    public static readonly TimeSpan MaxUndatedDelay = TimeSpan.FromHours(3);

    /// <inheritdoc />
    protected override ScheduleView Read(CompetitionEvent evt, GetSchedule query) =>
        Build(evt, query.Zone, player.GetStatus(), time.GetLocalNow());

    /// <summary>Builds a zone's schedule.</summary>
    /// <param name="evt">The event.</param>
    /// <param name="zone">The zone.</param>
    /// <param name="status">The player's status; it counts only when it plays this zone.</param>
    /// <param name="now">The local time now.</param>
    /// <returns>The schedule.</returns>
    internal static ScheduleView Build(CompetitionEvent evt, ZoneId zone, PlaybackStatus status, DateTimeOffset now)
    {
        var runOrder = evt.GetRunOrder(zone);
        var (plan, end) = ProgramTimes.Plan(evt, runOrder);
        if (status.Zone != zone || runOrder.StartTime is null)
        {
            // Not the zone being played: the plan is all there is to show.
            return new ScheduleView(zone, runOrder.StartTime, runOrder.Changeover,
                [.. plan.Select(p => new ScheduledLine(p.Item, p.Start, p.Start))], null, end);
        }

        TimeOnly? PlannedOf(ProgramItemId? item) => plan.FirstOrDefault(p => p.Item == item).Start;
        var delay = ProgramTimes.Delay(PlannedOf(status.CurrentItem), status.CurrentStartedAt, PlannedOf(status.NextItem), now);

        // Planned times are times of day: compared on another day they give
        // nonsense such as "670 min ahead of schedule" during a rehearsal.
        if (evt.Date is { } day ? day != DateOnly.FromDateTime(now.DateTime) : delay?.Duration() > MaxUndatedDelay)
        {
            delay = null;
        }
        var nextIndex = status.NextItem is { } next ? plan.ToList().FindIndex(p => p.Item == next) : plan.Count;
        var lines = plan.Select((p, i) => new ScheduledLine(
                p.Item, p.Start, i >= nextIndex || nextIndex < 0 ? p.Start?.Add(delay ?? TimeSpan.Zero) : null))
            .ToList();
        return new ScheduleView(zone, runOrder.StartTime, runOrder.Changeover, lines, delay, end?.Add(delay ?? TimeSpan.Zero));
    }
}

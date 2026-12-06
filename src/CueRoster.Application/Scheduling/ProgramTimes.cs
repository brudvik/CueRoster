using CueRoster.Domain;
using CueRoster.Domain.Scheduling;

namespace CueRoster.Application.Scheduling;

/// <summary>
/// Works out when each line of a program is planned to start, and how far
/// the show is behind (or ahead of) that plan.
/// </summary>
/// <remarks>
/// An entry takes its maximum time when it has one (that is what the rules
/// allow, and teams often use it all), otherwise the length of its music,
/// followed by the zone's changeover. A break takes its planned length, or
/// no time when none is given.
/// </remarks>
public static class ProgramTimes
{
    /// <summary>Differences larger than this are not a delay but a different day; they are ignored.</summary>
    private static readonly TimeSpan Implausible = TimeSpan.FromHours(12);

    /// <summary>Plans the start of every line.</summary>
    /// <param name="evt">The event.</param>
    /// <param name="runOrder">The zone's run order.</param>
    /// <returns>The planned start per line, in program order, and when the last line ends; all <see langword="null"/> without a start time.</returns>
    public static (IReadOnlyList<(ProgramItemId Item, TimeOnly? Start)> Lines, TimeOnly? End) Plan(CompetitionEvent evt, RunOrder runOrder)
    {
        ArgumentNullException.ThrowIfNull(evt);
        ArgumentNullException.ThrowIfNull(runOrder);
        var lines = new List<(ProgramItemId, TimeOnly?)>();
        var time = runOrder.StartTime;
        foreach (var item in runOrder.Items)
        {
            lines.Add((item.Id, time));
            time = time?.Add(Length(evt, runOrder, item));
        }

        return (lines, time);
    }

    /// <summary>
    /// Works out the delay: how much later than planned the current line
    /// started, or, when the next line's planned time has already passed, how
    /// late that line is by now. Negative when ahead.
    /// </summary>
    /// <param name="plannedCurrent">The planned start of the line last started by GO, if any.</param>
    /// <param name="startedAt">When that line started.</param>
    /// <param name="plannedNext">The planned start of the line GO starts next, if any.</param>
    /// <param name="now">The time now.</param>
    /// <returns>The delay, or <see langword="null"/> before the show has started (and is not late yet).</returns>
    public static TimeSpan? Delay(TimeOnly? plannedCurrent, DateTimeOffset? startedAt, TimeOnly? plannedNext, DateTimeOffset now)
    {
        var started = plannedCurrent is { } current && startedAt is { } at
            ? Plausible(TimeOnly.FromDateTime(at.DateTime) - current)
            : null;
        var late = plannedNext is { } next ? Plausible(TimeOnly.FromDateTime(now.DateTime) - next) : null;
        return started switch
        {
            null => late > TimeSpan.Zero ? late : null,
            { } s => late > s ? late : s,
        };
    }

    private static TimeSpan Length(CompetitionEvent evt, RunOrder runOrder, ProgramItem item)
    {
        if (item.EntryId is not { } id)
        {
            return item.Duration ?? TimeSpan.Zero;
        }

        var entry = evt.GetEntry(id);
        return (entry.MaxDuration ?? entry.TotalDuration) + runOrder.Changeover;
    }

    // TimeOnly subtraction wraps around midnight (it is always 0–24 h): turn
    // it into a signed difference, and drop what cannot be a delay.
    private static TimeSpan? Plausible(TimeSpan wrapped)
    {
        var signed = wrapped > TimeSpan.FromHours(12) ? wrapped - TimeSpan.FromHours(24) : wrapped;
        return signed.Duration() < Implausible ? signed : null;
    }
}

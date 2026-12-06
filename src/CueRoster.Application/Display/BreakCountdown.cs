using CueRoster.Application.Messaging;
using CueRoster.Application.Playback;
using CueRoster.Application.Session;
using CueRoster.Domain;

namespace CueRoster.Application.Display;

/// <summary>
/// A break with a planned length that GO has passed: how long is left. Shown
/// as a countdown on the hall screen and in the playback panel, which warns
/// when the break is nearly over so the next team can be called.
/// </summary>
/// <param name="Label">The break's text, such as "Prize giving".</param>
/// <param name="Duration">Its planned length.</param>
/// <param name="Remaining">How long is left; negative when the break runs over.</param>
public sealed record BreakCountdown(string Label, TimeSpan Duration, TimeSpan Remaining)
{
    /// <summary>When the playback panel starts warning that the break is ending.</summary>
    public static readonly TimeSpan WarnBefore = TimeSpan.FromMinutes(1);

    /// <summary>Gets whether the break is nearly over (or over).</summary>
    public bool IsEnding => Remaining <= WarnBefore;

    /// <summary>Gets whether the break has run over its planned length.</summary>
    public bool IsOver => Remaining < TimeSpan.Zero;

    /// <summary>Works out the countdown of the line on the floor.</summary>
    /// <param name="evt">The open event.</param>
    /// <param name="status">The player's status.</param>
    /// <param name="now">The time now.</param>
    /// <returns>The countdown, or <see langword="null"/> when the line on the floor is not a break with a planned length.</returns>
    public static BreakCountdown? From(CompetitionEvent evt, PlaybackStatus status, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(evt);
        ArgumentNullException.ThrowIfNull(status);
        if (status is not { Zone: { } zone, CurrentItem: { } item, CurrentStartedAt: { } started })
        {
            return null;
        }

        var line = evt.GetRunOrder(zone).Items.FirstOrDefault(i => i.Id == item);
        return line is { EntryId: null, Duration: { } duration }
            ? new BreakCountdown(line.Label ?? string.Empty, duration, duration - (now - started))
            : null;
    }
}

/// <summary>Reads the countdown of the break on the floor, if any.</summary>
public sealed record GetBreakCountdown : IQuery<BreakCountdown?>;

/// <summary>Handles <see cref="GetBreakCountdown"/>.</summary>
/// <param name="session">The open event.</param>
/// <param name="player">The player.</param>
/// <param name="time">The clock.</param>
public sealed class GetBreakCountdownHandler(IEventSession session, ShowPlayer player, TimeProvider time)
    : IQueryHandler<GetBreakCountdown, BreakCountdown?>
{
    /// <inheritdoc />
    public Task<BreakCountdown?> HandleAsync(GetBreakCountdown query, CancellationToken cancellationToken) =>
        Task.FromResult(session.Current is { } evt ? BreakCountdown.From(evt, player.GetStatus(), time.GetLocalNow()) : null);
}

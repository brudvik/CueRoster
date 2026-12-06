using CueRoster.Application.Playback;

namespace CueRoster.Application.Outputs;

/// <summary>What timecode should do now.</summary>
/// <param name="Running">Whether it runs; stopped, it is silent and a desk stops.</param>
/// <param name="Position">The time from GO, pauses included and stops left out (as the Sequence window counts).</param>
/// <param name="Hour">The hour the time is counted from (the entry's number, or 0).</param>
public sealed record TimecodeState(bool Running, TimeSpan Position, int Hour)
{
    /// <summary>Gets the frame to send, counted from 00:00:00:00.</summary>
    /// <param name="fps">Frames per second.</param>
    /// <returns>The frame number.</returns>
    public ulong Frame(int fps) => (ulong)((Hour * 3600L * fps) + (long)Math.Floor(Position.TotalSeconds * fps));
}

/// <summary>
/// Follows the show signals to give timecode its time: zero at GO, running
/// through waits and pauses, held at a stop or between tracks that each need
/// GO, and stopped at the end. The signals' own times are used, so a pause
/// and a start raised in the same moment leave no gap.
/// </summary>
public sealed class TimecodeClock
{
    private TimeSpan _before;
    private DateTimeOffset? _since;
    private int _hour;
    private bool _active;
    private bool _paused;

    /// <summary>Takes a signal.</summary>
    /// <param name="signal">The signal.</param>
    /// <param name="hourPerEntry">Whether each entry gets its own hour.</param>
    /// <returns>The new state when it changed, otherwise <see langword="null"/>.</returns>
    public TimecodeState? Apply(ShowSignal signal, bool hourPerEntry)
    {
        ArgumentNullException.ThrowIfNull(signal);
        switch (signal.Kind)
        {
            case ShowSignalKind.EntryStarted:
                _active = true;
                _paused = false;
                _hour = hourPerEntry ? Math.Clamp(signal.EntryNumber ?? 0, 0, 23) : 0;
                _before = TimeSpan.Zero;
                _since = signal.At;
                return new TimecodeState(true, TimeSpan.Zero, _hour);

            case ShowSignalKind.WaitStarted or ShowSignalKind.TrackStarted when _active && _since is null:
                _since = signal.At;
                return new TimecodeState(true, _before, _hour);

            case ShowSignalKind.Resumed when _active && _since is null && _paused:
                _paused = false;
                _since = signal.At;
                return new TimecodeState(true, _before, _hour);

            case ShowSignalKind.Paused when _active && _since is { } since:
                _paused = true;
                _before += signal.At - since;
                _since = null;
                return new TimecodeState(false, _before, _hour);

            // A jump in the music moves the time by as much, never below zero.
            case ShowSignalKind.Seeked when _active && signal.Duration is { } jump:
                var at = _before + (_since is { } started ? signal.At - started : TimeSpan.Zero);
                _before = at + jump < TimeSpan.Zero ? TimeSpan.Zero : at + jump;
                _since = _since is null ? null : signal.At;
                return new TimecodeState(_since is not null, _before, _hour);

            case ShowSignalKind.HoldStarted or ShowSignalKind.TrackEnded when _active && _since is { } since:
                _before += signal.At - since;
                _since = null;
                return new TimecodeState(false, _before, _hour);

            // A favorite replaces the music on the floor: the entry's time ends there.
            case ShowSignalKind.EntryEnded or ShowSignalKind.Stopped or ShowSignalKind.BreakStarted or ShowSignalKind.FavoriteStarted when _active:
                _before += _since is { } running ? signal.At - running : TimeSpan.Zero;
                _active = false;
                _paused = false;
                _since = null;
                return new TimecodeState(false, _before, _hour);

            default:
                return null;
        }
    }
}

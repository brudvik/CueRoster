namespace CueRoster.Application.Playback;

/// <summary>
/// Calls <see cref="ShowPlayer.Tick"/> regularly on a background timer, so
/// end points are honoured even when the UI is busy or minimised.
/// </summary>
/// <param name="player">The player to drive.</param>
/// <param name="clock">Creates the timer (a test clock can drive it by hand).</param>
public sealed class PlaybackTicker(ShowPlayer player, TimeProvider clock) : IDisposable
{
    /// <summary>
    /// How often the player is checked. A track stops at most this long after
    /// its end point, which is not audible as a cut in practice.
    /// </summary>
    public static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(40);

    private ITimer? _timer;

    /// <summary>Starts the timer; later calls do nothing.</summary>
    public void Start() => _timer ??= clock.CreateTimer(_ => TickSafely(), null, Interval, Interval);

    /// <summary>Stops the timer.</summary>
    public void Dispose() => _timer?.Dispose();

    private void TickSafely()
    {
        try
        {
            player.Tick();
        }
        catch (AudioException)
        {
            // A device that disappears mid-show must not take the timer (and
            // with it the process) down; the next command reports the error.
        }
    }
}

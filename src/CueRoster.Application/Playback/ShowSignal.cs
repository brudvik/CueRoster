namespace CueRoster.Application.Playback;

/// <summary>What happened in the show, for a <see cref="ShowSignal"/>.</summary>
public enum ShowSignalKind
{
    /// <summary>GO started an entry (a team is on the floor); <see cref="ShowSignal.Duration"/> is the wait before its music, if any.</summary>
    EntryStarted,

    /// <summary>GO passed a break.</summary>
    BreakStarted,

    /// <summary>A wait began: before an entry's first track, or a pause between two tracks of a sequence.</summary>
    WaitStarted,

    /// <summary>A track of the program started.</summary>
    TrackStarted,

    /// <summary>A cue point was reached; <see cref="ShowSignal.Label"/> is its name.</summary>
    CuePoint,

    /// <summary>A fade began: the end fade of a sequence, or a crossfade into the next track.</summary>
    FadeStarted,

    /// <summary>A track of the program reached its end point.</summary>
    TrackEnded,

    /// <summary>The last track of an entry ended.</summary>
    EntryEnded,

    /// <summary>The operator stopped the music (at once or with a fade).</summary>
    Stopped,

    /// <summary>A favorite started, such as break music.</summary>
    FavoriteStarted,

    /// <summary>A sequence stopped after a track and waits for the operator's GO; <see cref="ShowSignal.Track"/> is the track that GO starts.</summary>
    HoldStarted,
}

/// <summary>
/// A moment in the show that other equipment can follow, such as a lighting
/// desk changing scene when a track starts or a cue point is reached. Plain
/// values only, so an output can send it on (OSC, MIDI, DMX) without the event.
/// </summary>
/// <param name="Kind">What happened.</param>
/// <param name="At">When.</param>
/// <param name="Zone">The zone that plays.</param>
/// <param name="Item">The program line.</param>
/// <param name="Entry">The entry, if any.</param>
/// <param name="Track">The track, if any.</param>
/// <param name="Team">The team's name, or the break's or favorite's title.</param>
/// <param name="Title">The track's title, if any.</param>
/// <param name="Label">The cue point's name, for <see cref="ShowSignalKind.CuePoint"/>.</param>
/// <param name="Duration">The length of a wait or a fade, if it has one.</param>
public sealed record ShowSignal(
    ShowSignalKind Kind,
    DateTimeOffset At,
    Guid? Zone,
    Guid? Item,
    Guid? Entry,
    Guid? Track,
    string? Team,
    string? Title,
    string? Label = null,
    TimeSpan? Duration = null);

/// <summary>
/// Sends show signals on to other equipment, such as a lighting desk. Every
/// registered output receives every signal, on the thread that raised it:
/// return quickly, and never throw (a failing output must not stop the show).
/// </summary>
public interface IShowSignalOutput
{
    /// <summary>Sends one signal.</summary>
    /// <param name="signal">The signal.</param>
    void Send(ShowSignal signal);
}

/// <summary>Passes the player's signals to every <see cref="IShowSignalOutput"/>.</summary>
public sealed class ShowSignalRelay : IDisposable
{
    private readonly ShowPlayer _player;
    private readonly IReadOnlyList<IShowSignalOutput> _outputs;

    /// <summary>Creates the relay and starts listening.</summary>
    /// <param name="player">The player that raises the signals.</param>
    /// <param name="outputs">Where to send them; none is fine.</param>
    public ShowSignalRelay(ShowPlayer player, IEnumerable<IShowSignalOutput> outputs)
    {
        ArgumentNullException.ThrowIfNull(player);
        _player = player;
        _outputs = [.. outputs];
        _player.Signal += OnSignal;
    }

    /// <summary>Stops listening.</summary>
    public void Dispose() => _player.Signal -= OnSignal;

    private void OnSignal(object? sender, ShowSignal signal)
    {
        foreach (var output in _outputs)
        {
            try
            {
                output.Send(signal);
            }
#pragma warning disable CA1031 // An output is outside equipment: whatever it throws, the show goes on.
            catch (Exception)
#pragma warning restore CA1031
            {
            }
        }
    }
}

/// <summary>Gets the latest show signals, newest last.</summary>
public sealed record GetRecentSignals : Messaging.IQuery<IReadOnlyList<ShowSignal>>;

/// <summary>Handles <see cref="GetRecentSignals"/>.</summary>
/// <param name="player">The player that keeps them.</param>
public sealed class GetRecentSignalsHandler(ShowPlayer player) : Messaging.IQueryHandler<GetRecentSignals, IReadOnlyList<ShowSignal>>
{
    /// <inheritdoc />
    public Task<IReadOnlyList<ShowSignal>> HandleAsync(GetRecentSignals query, CancellationToken cancellationToken) =>
        Task.FromResult(player.GetRecentSignals());
}

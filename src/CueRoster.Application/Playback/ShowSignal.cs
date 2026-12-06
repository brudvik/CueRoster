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

    /// <summary>A test from the outputs window, sent to one receiver to check its address.</summary>
    Test,

    /// <summary>The operator paused what plays.</summary>
    Paused,

    /// <summary>The operator resumed what was paused.</summary>
    Resumed,

    /// <summary>
    /// The operator moved the play position; <see cref="ShowSignal.Duration"/> is
    /// how far it jumped, negative when backwards.
    /// </summary>
    Seeked,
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
    TimeSpan? Duration = null)
{
    /// <summary>Gets the zone's name, so equipment shared by several zones can tell them apart.</summary>
    public string? ZoneName { get; init; }

    /// <summary>Gets the name of the computer that plays, for the same reason.</summary>
    public string? Machine { get; init; }

    /// <summary>Gets what kind of equipment a cue point is for, for <see cref="ShowSignalKind.CuePoint"/>.</summary>
    public Domain.Teams.CueKind? CueKind { get; init; }

    /// <summary>Gets a cue point's value (a desk's cue number, a note or a text), if it has one.</summary>
    public string? Value { get; init; }

    /// <summary>Gets the entry's number in the program, from 1, for timecode with an hour per entry.</summary>
    public int? EntryNumber { get; init; }

    /// <summary>Gets whether it comes from a rehearsal in the Sequence window rather than the show.</summary>
    public bool IsRehearsal { get; init; }

    /// <summary>Gets the one receiver a test is for; <see langword="null"/> for every receiver.</summary>
    public Guid? OnlyTarget { get; init; }
}

/// <summary>
/// Sends show signals on to other equipment, such as a lighting desk. Every
/// registered output receives every signal, in order, on a thread of its own
/// (see <see cref="ShowSignalRelay"/>): it may block on the network or a
/// driver without holding up the music. An exception is swallowed.
/// </summary>
public interface IShowSignalOutput
{
    /// <summary>Sends one signal.</summary>
    /// <param name="signal">The signal.</param>
    void Send(ShowSignal signal);
}

/// <summary>
/// Passes the player's signals to every <see cref="IShowSignalOutput"/>, each
/// through a queue of its own, so the player never waits for equipment.
/// </summary>
public sealed class ShowSignalRelay : IDisposable
{
    private readonly ShowPlayer _player;
    private readonly IReadOnlyList<ShowSignalQueue> _outputs;
    private readonly Queue<ShowSignal> _sent = new();
    private readonly Lock _gate = new();

    /// <summary>Creates the relay and starts listening.</summary>
    /// <param name="player">The player that raises the signals.</param>
    /// <param name="outputs">Where to send them; none is fine.</param>
    public ShowSignalRelay(ShowPlayer player, IEnumerable<IShowSignalOutput> outputs)
    {
        ArgumentNullException.ThrowIfNull(player);
        _player = player;
        _outputs = [.. outputs.Select(output => new ShowSignalQueue(output))];
        _player.Signal += OnSignal;
    }

    /// <summary>Stops listening and lets the outputs send what is still queued.</summary>
    public void Dispose()
    {
        _player.Signal -= OnSignal;
        foreach (var output in _outputs)
        {
            output.Dispose();
        }
    }

    /// <summary>Sends a signal that does not come from the player, such as a test or a rehearsal's.</summary>
    /// <param name="signal">The signal.</param>
    public void Publish(ShowSignal signal) => OnSignal(this, signal);

    /// <summary>Gets the latest signals sent, tests and rehearsals included, newest last.</summary>
    /// <returns>Up to <see cref="ShowPlayer.RecentSignalCount"/> signals.</returns>
    public IReadOnlyList<ShowSignal> GetSent()
    {
        lock (_gate)
        {
            return [.. _sent];
        }
    }

    private void OnSignal(object? sender, ShowSignal signal)
    {
        lock (_gate)
        {
            _sent.Enqueue(signal);
            while (_sent.Count > ShowPlayer.RecentSignalCount)
            {
                _sent.Dequeue();
            }

            // Under the lock, so every output gets signals in the order of the log. Adding never blocks.
            foreach (var output in _outputs)
            {
                output.Add(signal);
            }
        }
    }
}

/// <summary>Gets the latest show signals, newest last.</summary>
public sealed record GetRecentSignals : Messaging.IQuery<IReadOnlyList<ShowSignal>>;

/// <summary>Gets the latest signals sent to the outputs, tests and rehearsals included, newest last.</summary>
public sealed record GetSentSignals : Messaging.IQuery<IReadOnlyList<ShowSignal>>;

/// <summary>Handles <see cref="GetSentSignals"/>.</summary>
/// <param name="relay">The relay that keeps them.</param>
public sealed class GetSentSignalsHandler(ShowSignalRelay relay) : Messaging.IQueryHandler<GetSentSignals, IReadOnlyList<ShowSignal>>
{
    /// <inheritdoc />
    public Task<IReadOnlyList<ShowSignal>> HandleAsync(GetSentSignals query, CancellationToken cancellationToken) =>
        Task.FromResult(relay.GetSent());
}

/// <summary>Handles <see cref="GetRecentSignals"/>.</summary>
/// <param name="player">The player that keeps them.</param>
public sealed class GetRecentSignalsHandler(ShowPlayer player) : Messaging.IQueryHandler<GetRecentSignals, IReadOnlyList<ShowSignal>>
{
    /// <inheritdoc />
    public Task<IReadOnlyList<ShowSignal>> HandleAsync(GetRecentSignals query, CancellationToken cancellationToken) =>
        Task.FromResult(player.GetRecentSignals());
}

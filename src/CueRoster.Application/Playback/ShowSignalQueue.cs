using System.Threading.Channels;

namespace CueRoster.Application.Playback;

/// <summary>
/// Hands signals to one <see cref="IShowSignalOutput"/> on a thread of its own,
/// in order. Outputs talk to outside equipment (a name lookup, a slow MIDI
/// driver), and the player raises signals from its timer: a slow or hanging
/// output must never hold up the music, nor the other outputs.
/// </summary>
internal sealed class ShowSignalQueue : IDisposable
{
    // Far more than a show raises in the time an output may hang; if it is ever
    // full, the oldest signals go first, as they are the least useful by then.
    private const int Capacity = 256;

    // How long closing waits for signals still queued, such as a final stop.
    private static readonly TimeSpan DrainTime = TimeSpan.FromSeconds(1);

    private readonly IShowSignalOutput _output;
    private readonly Channel<ShowSignal> _signals = Channel.CreateBounded<ShowSignal>(
        new BoundedChannelOptions(Capacity) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });

    private readonly Task _worker;

    /// <summary>Creates the queue and starts its thread.</summary>
    /// <param name="output">The output it feeds.</param>
    public ShowSignalQueue(IShowSignalOutput output)
    {
        _output = output;

        // A thread of its own rather than the pool: an output may block for a while.
        _worker = Task.Factory.StartNew(Run, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
    }

    /// <summary>Queues a signal; returns at once.</summary>
    /// <param name="signal">The signal.</param>
    public void Add(ShowSignal signal) => _signals.Writer.TryWrite(signal);

    /// <summary>Stops taking signals and gives the queued ones a moment to go out.</summary>
    public void Dispose()
    {
        _signals.Writer.TryComplete();
        _worker.Wait(DrainTime);
    }

    private void Run()
    {
        var reader = _signals.Reader;

        // Blocking waits are fine here: this thread does nothing else.
        while (reader.WaitToReadAsync().AsTask().GetAwaiter().GetResult())
        {
            while (reader.TryRead(out var signal))
            {
                try
                {
                    _output.Send(signal);
                }
#pragma warning disable CA1031 // An output is outside equipment: whatever it throws, the show goes on.
                catch (Exception)
#pragma warning restore CA1031
                {
                }
            }
        }
    }
}

using System.Collections.Concurrent;
using CueRoster.Application.Playback;

namespace CueRoster.Application.Tests.Outputs;

/// <summary>Every output gets its signals on a queue of its own, so slow equipment never holds up the show.</summary>
public sealed class ShowSignalRelayTests
{
    private static ShowSignal Signal(ShowSignalKind kind) =>
        new(kind, DateTimeOffset.Now, null, null, null, null, null, null);

    [Fact]
    public void A_hanging_output_holds_up_neither_the_player_nor_the_other_outputs()
    {
        using var release = new ManualResetEventSlim();
        var hanging = new Output(release);
        var quick = new Output(null);
        var host = new TestHost();
        using (var relay = new ShowSignalRelay(host.Player, [hanging, quick]))
        {
            relay.Publish(Signal(ShowSignalKind.EntryStarted));    // returns at once although one output hangs
            relay.Publish(Signal(ShowSignalKind.TrackStarted));
            relay.Publish(Signal(ShowSignalKind.Stopped));

            Assert.True(SpinWait.SpinUntil(() => quick.Received.Count == 3, TimeSpan.FromSeconds(5)));
            Assert.Equal([ShowSignalKind.EntryStarted, ShowSignalKind.TrackStarted, ShowSignalKind.Stopped], quick.Received);
            release.Set();
        }

        // Closing lets what is queued go out, in order.
        Assert.Equal([ShowSignalKind.EntryStarted, ShowSignalKind.TrackStarted, ShowSignalKind.Stopped], hanging.Received);
    }

    [Fact]
    public void An_output_that_throws_keeps_getting_signals()
    {
        var failing = new Output(null) { Throws = true };
        using (var relay = new ShowSignalRelay(new TestHost().Player, [failing]))
        {
            relay.Publish(Signal(ShowSignalKind.TrackStarted));
            relay.Publish(Signal(ShowSignalKind.TrackEnded));
        }

        Assert.Equal(2, failing.Received.Count);
    }

    private sealed class Output(ManualResetEventSlim? wait) : IShowSignalOutput
    {
        public ConcurrentQueue<ShowSignalKind> Received { get; } = new();

        public bool Throws { get; init; }

        public void Send(ShowSignal signal)
        {
            wait?.Wait(TimeSpan.FromSeconds(5));
            Received.Enqueue(signal.Kind);
            if (Throws)
            {
                throw new InvalidOperationException("The desk is gone.");
            }
        }
    }
}

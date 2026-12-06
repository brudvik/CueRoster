using CueRoster.Application.Outputs;
using CueRoster.Application.Playback;

namespace CueRoster.Application.Tests.Outputs;

/// <summary>Timecode follows the show: zero at GO, through pauses, held at a stop.</summary>
public sealed class TimecodeClockTests
{
    private static readonly DateTimeOffset Go = new(2027, 4, 24, 19, 0, 0, TimeSpan.Zero);

    private static ShowSignal At(ShowSignalKind kind, double seconds) =>
        new(kind, Go.AddSeconds(seconds), null, null, null, null, null, null) { EntryNumber = 3 };

    [Fact]
    public void Time_runs_from_go_through_pauses_and_holds_at_a_stop()
    {
        var clock = new TimecodeClock();

        Assert.Equal(new TimecodeState(true, TimeSpan.Zero, 3), clock.Apply(At(ShowSignalKind.EntryStarted, 0), hourPerEntry: true));
        Assert.Null(clock.Apply(At(ShowSignalKind.WaitStarted, 0), true));      // still running: the wait counts
        Assert.Null(clock.Apply(At(ShowSignalKind.TrackStarted, 5), true));
        Assert.Equal(new TimecodeState(false, TimeSpan.FromSeconds(65), 3), clock.Apply(At(ShowSignalKind.HoldStarted, 65), true));
        Assert.Equal(new TimecodeState(true, TimeSpan.FromSeconds(65), 3), clock.Apply(At(ShowSignalKind.TrackStarted, 300), true));
        Assert.Equal(new TimecodeState(false, TimeSpan.FromSeconds(75), 3), clock.Apply(At(ShowSignalKind.EntryEnded, 310), true));
    }

    [Fact]
    public void The_frame_counts_the_hour_and_whole_frames()
    {
        Assert.Equal((ulong)((3 * 3600 * 25) + 1638), new TimecodeState(true, TimeSpan.FromSeconds(65.52), 3).Frame(25));
        Assert.Equal(0, new TimecodeClock().Apply(At(ShowSignalKind.EntryStarted, 0), hourPerEntry: false)!.Hour);
    }
}

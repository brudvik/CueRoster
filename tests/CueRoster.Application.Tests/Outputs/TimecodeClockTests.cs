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
    public void Time_holds_while_the_music_is_paused_and_ends_when_a_favorite_takes_over()
    {
        var clock = new TimecodeClock();
        clock.Apply(At(ShowSignalKind.EntryStarted, 0), true);

        Assert.Equal(new TimecodeState(false, TimeSpan.FromSeconds(10), 3), clock.Apply(At(ShowSignalKind.Paused, 10), true));
        Assert.Equal(new TimecodeState(true, TimeSpan.FromSeconds(10), 3), clock.Apply(At(ShowSignalKind.Resumed, 30), true));
        Assert.Equal(new TimecodeState(false, TimeSpan.FromSeconds(15), 3), clock.Apply(At(ShowSignalKind.FavoriteStarted, 35), true));
        Assert.Null(clock.Apply(At(ShowSignalKind.Resumed, 40), true));
    }

    [Fact]
    public void Time_jumps_with_the_music_and_never_below_zero()
    {
        var clock = new TimecodeClock();
        clock.Apply(At(ShowSignalKind.EntryStarted, 0), true);

        Assert.Equal(new TimecodeState(true, TimeSpan.FromSeconds(40), 3),
            clock.Apply(At(ShowSignalKind.Seeked, 10) with { Duration = TimeSpan.FromSeconds(30) }, true));
        Assert.Equal(new TimecodeState(false, TimeSpan.FromSeconds(45), 3), clock.Apply(At(ShowSignalKind.Paused, 15), true));
        Assert.Equal(new TimecodeState(false, TimeSpan.Zero, 3),
            clock.Apply(At(ShowSignalKind.Seeked, 20) with { Duration = TimeSpan.FromSeconds(-60) }, true));
        Assert.Equal(new TimecodeState(true, TimeSpan.Zero, 3), clock.Apply(At(ShowSignalKind.Resumed, 25), true));
    }

    [Fact]
    public void The_frame_counts_the_hour_and_whole_frames()
    {
        Assert.Equal((ulong)((3 * 3600 * 25) + 1638), new TimecodeState(true, TimeSpan.FromSeconds(65.52), 3).Frame(25));
        Assert.Equal(0, new TimecodeClock().Apply(At(ShowSignalKind.EntryStarted, 0), hourPerEntry: false)!.Hour);
    }
}

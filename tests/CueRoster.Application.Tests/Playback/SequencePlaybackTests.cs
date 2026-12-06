using CueRoster.Application.Events;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Application.Scheduling;
using CueRoster.Application.Teams;
using CueRoster.Application.Venues;
using CueRoster.Domain;
using CueRoster.Domain.Teams;

namespace CueRoster.Application.Tests.Playback;

/// <summary>An entry's sequence played: wait, pause or crossfade, end fade, cue points and signals.</summary>
public sealed class SequencePlaybackTests
{
    private readonly TestHost _host = new();
    private EntryId _entry;
    private TrackId _intro;     // 30 s
    private TrackId _show;      // 90 s, trimmed 5–80 s

    private async Task SetUp(Func<TrackId, TrackId, EntrySequence> build)
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        var zone = await _host.Send(new AddZone(await _host.Send(new AddHall("Hall A")), "Sone 1"));
        _entry = await _host.Send(new AddEntry(await _host.Send(new RegisterTeam("Fjordbyen", null)), "Show", null, null));
        _intro = await _host.Send(new AttachTrack(_entry, "Intro", TestHost.Audio(30), null));
        _show = await _host.Send(new AttachTrack(_entry, "Show", TestHost.Audio(90), null));
        await _host.Send(new TrimTrack(_entry, _show, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(80)));
        await _host.Send(new ScheduleEntry(zone, _entry, null));
        await _host.Send(new SetSequence(_entry, build(_intro, _show)));
    }

    private void At(TimeSpan position)
    {
        _host.Sound.Playing.Position = position;
        _host.Player.Tick();
    }

    private void Wait(TimeSpan time)
    {
        _host.Clock.Advance(time);
        _host.Player.Tick();
    }

    [Fact]
    public async Task One_go_runs_the_whole_entry_with_its_waits_cue_points_and_end_fade()
    {
        await SetUp((intro, show) => new EntrySequence(
            TimeSpan.FromSeconds(5),
            [new TrackTransition(show, TimeSpan.FromSeconds(3), false)],
            TimeSpan.FromSeconds(4),
            [new CuePoint(Guid.NewGuid(), intro, TimeSpan.FromSeconds(10), "Lights blue")]));

        await _host.Send(new Go());
        Assert.DoesNotContain(_host.Sound.Live, c => c.IsPlaying);
        var waiting = (await _host.Query(new GetPlaybackStatus())).Waiting!;
        Assert.Equal((TimeSpan.FromSeconds(5), "Intro", true), (waiting.Left, waiting.Track, waiting.IsFirst));

        Wait(TimeSpan.FromSeconds(5));                     // the start delay
        Assert.EndsWith("Intro", (await _host.Query(new GetPlaybackStatus())).Detail);
        At(TimeSpan.FromSeconds(10));                      // the cue point
        At(TimeSpan.FromSeconds(30));                      // the intro ends: a 3 s pause
        Assert.Equal(TimeSpan.FromSeconds(3), (await _host.Query(new GetPlaybackStatus())).Waiting!.Left);

        Wait(TimeSpan.FromSeconds(3));
        Assert.Equal(TimeSpan.FromSeconds(5), _host.Sound.Playing.Position);   // the show, from its trim point
        At(TimeSpan.FromSeconds(76));                      // 4 s before the end: the fade
        Assert.Equal(0f, _host.Sound.Playing.FadeTarget);
        At(TimeSpan.FromSeconds(80));

        Assert.Equal(
            [ShowSignalKind.EntryStarted, ShowSignalKind.WaitStarted, ShowSignalKind.TrackStarted, ShowSignalKind.CuePoint,
             ShowSignalKind.TrackEnded, ShowSignalKind.WaitStarted, ShowSignalKind.TrackStarted, ShowSignalKind.FadeStarted,
             ShowSignalKind.TrackEnded, ShowSignalKind.EntryEnded],
            (await _host.Query(new GetRecentSignals())).Select(s => s.Kind));
        Assert.Equal("Lights blue", (await _host.Query(new GetRecentSignals())).Single(s => s.Kind == ShowSignalKind.CuePoint).Label);
    }

    [Fact]
    public async Task A_crossfade_starts_the_next_track_while_the_first_fades_out()
    {
        await SetUp((_, show) => EntrySequence.Straight with { Transitions = [new TrackTransition(show, TimeSpan.FromSeconds(2), true)] });

        await _host.Send(new Go());
        var intro = _host.Sound.Playing;
        At(TimeSpan.FromSeconds(28));

        Assert.Equal(0f, intro.FadeTarget);
        Assert.False(intro.Disposed);                      // still fading
        Assert.Contains(_host.Sound.Live, c => c != intro && c.IsPlaying && c.Position == TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Go_during_the_wait_starts_at_once_and_stop_cancels_a_pause()
    {
        await SetUp((_, show) => new EntrySequence(TimeSpan.FromSeconds(30), [new TrackTransition(show, TimeSpan.FromSeconds(10), false)], null, []));

        await _host.Send(new Go());
        await _host.Send(new Go());                        // the team is ready early
        Assert.Equal(TimeSpan.Zero, _host.Sound.Playing.Position);

        At(TimeSpan.FromSeconds(30));                      // a 10 s pause before the show
        await _host.Send(new StopPlayback(TimeSpan.Zero));
        Wait(TimeSpan.FromSeconds(10));

        Assert.DoesNotContain(_host.Sound.Live, c => c.IsPlaying);
        Assert.Null((await _host.Query(new GetPlaybackStatus())).Waiting);
    }

    [Fact]
    public async Task A_stop_waits_for_go_and_go_plays_on()
    {
        await SetUp((_, show) => EntrySequence.Straight with { Transitions = [new TrackTransition(show, TimeSpan.FromSeconds(5), false, Hold: true)] });

        await _host.Send(new Go());
        At(TimeSpan.FromSeconds(30));                      // the intro ends: the stop
        Wait(TimeSpan.FromMinutes(5));                     // however long the speech takes

        var waiting = (await _host.Query(new GetPlaybackStatus())).Waiting!;
        Assert.True(waiting.IsHold);
        Assert.DoesNotContain(_host.Sound.Live, c => c.IsPlaying);

        await _host.Send(new Go());
        Assert.Equal(TimeSpan.FromSeconds(5), _host.Sound.Playing.Position);   // the show, from its trim point
        Assert.Contains(ShowSignalKind.HoldStarted, (await _host.Query(new GetRecentSignals())).Select(s => s.Kind));
    }

    [Fact]
    public async Task A_fade_in_leaves_the_volume_alone_and_fades_the_level_from_silence_to_full()
    {
        // Regression: the volume was set to 0 and faded "to the volume", but
        // the engine multiplies volume and fade level, so the track stayed silent.
        await SetUp((_, _) => EntrySequence.Straight with { FadeIn = TimeSpan.FromSeconds(2) });

        await _host.Send(new Go());

        var intro = _host.Sound.Playing;
        Assert.Equal((1f, 0f, 1f), (intro.Volume, intro.FadeStart, intro.FadeTarget));
    }

    [Fact]
    public async Task The_first_track_fades_in_and_an_equal_power_crossfade_follows_a_curve()
    {
        await SetUp((_, show) => EntrySequence.Straight with
        {
            Transitions = [new TrackTransition(show, TimeSpan.FromSeconds(4), true)],
            FadeIn = TimeSpan.FromSeconds(2),
            Curve = FadeCurve.EqualPower,
        });

        await _host.Send(new Go());
        var intro = _host.Sound.Playing;
        Assert.Equal(1f, intro.Volume);                    // the volume stays (the fade level multiplies it) ...
        Assert.Equal(0f, intro.FadeStart);                 // ... the fade starts silent ...
        Assert.InRange(intro.FadeTarget!.Value, 0.01f, 0.1f);   // ... and rises along the curve (sin), first step small

        At(TimeSpan.FromSeconds(26));                      // the crossfade begins: 4 s before the end
        var show = _host.Sound.Live.Single(c => c != intro);
        Assert.Equal((1f, 0f), (show.Volume, show.FadeStart));
        Wait(TimeSpan.FromSeconds(2));                     // halfway
        Assert.InRange(intro.FadeTarget!.Value, 0.65f, 0.75f);  // cos(45°) ≈ 0.71, not the linear 0.5
        Assert.InRange(show.FadeTarget!.Value, 0.65f, 0.75f);
    }

    [Fact]
    public async Task A_cue_point_signal_names_its_kind_value_zone_and_computer()
    {
        await SetUp((intro, _) => EntrySequence.Straight with
        {
            CuePoints = [new CuePoint(Guid.NewGuid(), intro, TimeSpan.FromSeconds(2), "Blue", CueKind.Light, "12.5")],
        });

        await _host.Send(new Go());
        At(TimeSpan.FromSeconds(2));

        var signal = (await _host.Query(new GetRecentSignals())).Single(s => s.Kind == ShowSignalKind.CuePoint);
        Assert.Equal((CueKind.Light, "12.5", "Sone 1"), (signal.CueKind, signal.Value, signal.ZoneName));
        Assert.NotNull(signal.Machine);
    }

    [Fact]
    public async Task The_player_reminds_of_a_stop_and_of_the_end_shortly_before()
    {
        await SetUp((_, show) => EntrySequence.Straight with { Transitions = [new TrackTransition(show, TimeSpan.Zero, false, Hold: true)] });

        await _host.Send(new Go());
        At(TimeSpan.FromSeconds(10));
        Assert.Null((await _host.Query(new GetPlaybackStatus())).Ahead);       // 20 s left: not yet
        At(TimeSpan.FromSeconds(22));
        Assert.Equal(new StopAhead(TimeSpan.FromSeconds(8), IsEnd: false), (await _host.Query(new GetPlaybackStatus())).Ahead);

        At(TimeSpan.FromSeconds(30));                                          // the stop
        await _host.Send(new Go());
        At(TimeSpan.FromSeconds(70));                                          // the show ends at 80 s
        Assert.Equal(new StopAhead(TimeSpan.FromSeconds(10), IsEnd: true), (await _host.Query(new GetPlaybackStatus())).Ahead);
    }

    [Fact]
    public async Task A_text_cue_point_shows_on_the_hall_screen_for_a_while()
    {
        await SetUp((intro, _) => EntrySequence.Straight with
        {
            CuePoints = [new CuePoint(Guid.NewGuid(), intro, TimeSpan.FromSeconds(2), "Welcome", CueKind.Text, "Welcome, Fjordbyen!")],
        });

        await _host.Send(new Go());
        At(TimeSpan.FromSeconds(2));
        Assert.Equal("Welcome, Fjordbyen!", (await _host.Query(new Display.GetHallDisplay()))!.Caption);

        Wait(Display.GetHallDisplayHandler.CaptionTime);
        Assert.Null((await _host.Query(new Display.GetHallDisplay()))!.Caption);
    }

    [Fact]
    public async Task A_jump_skips_the_cue_points_passed_and_a_jump_back_fires_them_again()
    {
        await SetUp((intro, _) => EntrySequence.Straight with
        {
            CuePoints = [new CuePoint(Guid.NewGuid(), intro, TimeSpan.FromSeconds(10), "Blue", CueKind.Light, "1")],
        });
        async Task<IReadOnlyList<ShowSignal>> Signals() => await _host.Query(new GetRecentSignals());

        await _host.Send(new Go());
        At(TimeSpan.FromSeconds(2));
        await _host.Send(new SeekPlayback(TimeSpan.FromSeconds(20)));
        _host.Player.Tick();
        Assert.DoesNotContain(await Signals(), s => s.Kind == ShowSignalKind.CuePoint);
        Assert.Equal(TimeSpan.FromSeconds(18), (await Signals()).Single(s => s.Kind == ShowSignalKind.Seeked).Duration);

        await _host.Send(new SeekPlayback(TimeSpan.FromSeconds(5)));
        At(TimeSpan.FromSeconds(10));
        Assert.Single(await Signals(), s => s.Kind == ShowSignalKind.CuePoint);
    }
}

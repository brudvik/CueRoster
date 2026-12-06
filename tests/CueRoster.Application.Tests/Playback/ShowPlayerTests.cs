using CueRoster.Application.Events;
using CueRoster.Application.Favorites;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Application.Scheduling;
using CueRoster.Application.Teams;
using CueRoster.Application.Venues;
using CueRoster.Domain;
using CueRoster.Domain.Music;

namespace CueRoster.Application.Tests.Playback;

/// <summary>The show logic: GO, back, favorites, end points and the live status, against a fake output.</summary>
public sealed class ShowPlayerTests
{
    private readonly TestHost _host = new();
    private ZoneId _zone;
    private EntryId _opening;   // two tracks: "Intro" (30 s) and "Show" (90 s, trimmed 5–80 s)
    private EntryId _solo;      // one track, max 1:00
    private AudioAsset _soloMusic = TestHost.Audio(70);
    private ProgramItemId _breakItem;

    private async Task SetUp()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        var hall = await _host.Send(new AddHall("Hall A"));
        _zone = await _host.Send(new AddZone(hall, "Sone 1"));
        var team = await _host.Send(new RegisterTeam("Fjordbyen Drill", null));

        _opening = await _host.Send(new AddEntry(team, "Åpning", null, TimeSpan.FromMinutes(2)));
        await _host.Send(new AttachTrack(_opening, "Intro", TestHost.Audio(30), null));
        var show = await _host.Send(new AttachTrack(_opening, "Show", TestHost.Audio(90), null));
        await _host.Send(new TrimTrack(_opening, show, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(80)));

        _solo = await _host.Send(new AddEntry(team, "Solo", null, TimeSpan.FromMinutes(1)));
        await _host.Send(new AttachTrack(_solo, "Solo", _soloMusic, null));

        await _host.Send(new ScheduleEntry(_zone, _opening, null));
        _breakItem = await _host.Send(new AddBreak(_zone, "Pause", null));
        await _host.Send(new ScheduleEntry(_zone, _solo, null));
    }

    private Task<PlaybackStatus> Status() => _host.Query(new GetPlaybackStatus());

    [Fact]
    public async Task Go_plays_each_track_then_passes_breaks_silently_and_stops_at_the_end()
    {
        await SetUp();

        Assert.True(await _host.Send(new Go()));
        Assert.Equal("Intro", (await Status()).Detail?.Split(" · ")[1]);

        Assert.True(await _host.Send(new Go()));
        var second = _host.Sound.Playing;
        Assert.Equal(TimeSpan.FromSeconds(5), second.Position); // started at its trim point

        Assert.True(await _host.Send(new Go()));                // the break
        Assert.DoesNotContain(_host.Sound.Live, c => c.IsPlaying);
        Assert.Equal(_breakItem, (await Status()).CurrentItem);

        Assert.True(await _host.Send(new Go()));                // solo
        Assert.Equal(_solo, (await Status()).Entry);
        Assert.False(await _host.Send(new Go()));               // end of program
    }

    [Fact]
    public async Task A_track_stops_at_its_end_point()
    {
        await SetUp();
        await _host.Send(new StepForward());
        await _host.Send(new Go());
        var clip = _host.Sound.Playing;

        clip.Position = TimeSpan.FromSeconds(79.9);
        _host.Player.Tick();
        Assert.True(clip.IsPlaying);

        clip.Position = TimeSpan.FromSeconds(80);
        _host.Player.Tick();
        Assert.True(clip.Disposed);
        Assert.Equal(PlaybackState.Idle, (await Status()).State);
    }

    [Fact]
    public async Task Favorites_fade_out_the_track_and_keep_the_place_in_the_program()
    {
        await SetUp();
        var favorite = await _host.Send(new AddFavorite("Pausemusikk", TestHost.Audio(200)));
        await _host.Send(new Go());
        var intro = _host.Sound.Playing;

        await _host.Send(new PlayFavorite(favorite));

        Assert.Equal(0f, intro.FadeTarget);
        var status = await Status();
        Assert.Equal(PlaybackSource.Favorite, status.Source);
        Assert.Equal(1, status.NextTrackIndex);                 // still points at "Show"

        _host.Clock.Advance(ShowPlayer.FavoriteCrossFade);
        _host.Player.Tick();
        Assert.True(intro.Disposed);

        await _host.Send(new StopPlayback(TimeSpan.FromSeconds(3)));
        await _host.Send(new Go());
        var show = Assert.Single(_host.Sound.Live, c => c.IsPlaying && c.FadeTarget is null);
        Assert.Equal(TimeSpan.FromSeconds(5), show.Position);    // "Show", while the favorite fades
    }

    [Fact]
    public async Task Back_and_skip_move_the_cursor_without_touching_what_plays()
    {
        await SetUp();
        await _host.Send(new Go());
        var intro = _host.Sound.Playing;

        await _host.Send(new StepForward());                     // skips "Show"
        Assert.Equal(_breakItem, (await Status()).NextItem);
        await _host.Send(new StepForward());
        await _host.Send(new StepBack());
        await _host.Send(new StepBack());

        Assert.True(intro.IsPlaying);
        Assert.Equal(1, (await Status()).NextTrackIndex);       // back on "Show"
    }

    [Fact]
    public async Task The_cursor_follows_its_line_when_the_program_is_reordered()
    {
        await SetUp();
        var lines = (await _host.Query(new GetRunOrder(_zone))).Lines;
        await _host.Send(new CueProgramItem(lines[2].Item));      // solo is next

        await _host.Send(new MoveProgramItem(_zone, lines[2].Item, 0));
        await _host.Send(new Go());

        Assert.Equal(_solo, (await Status()).Entry);
    }

    [Fact]
    public async Task After_GO_moving_the_next_team_down_does_not_drag_GO_along()
    {
        await SetUp();
        var lines = (await _host.Query(new GetRunOrder(_zone))).Lines;
        await _host.Send(new CueProgramItem(lines[1].Item)); // the break is next
        await _host.Send(new Go());                           // the break plays

        // Solo is next, but is not ready: it goes to the top, out of the way.
        await _host.Send(new MoveProgramItem(_zone, lines[2].Item, 0));

        Assert.False(await _host.Send(new Go()));             // nothing after the break any more
    }

    [Fact]
    public async Task An_entry_added_after_the_end_is_reached_by_GO()
    {
        await SetUp();
        var lines = (await _host.Query(new GetRunOrder(_zone))).Lines;
        await _host.Send(new CueProgramItem(lines[2].Item));
        await _host.Send(new Go());                           // solo, the last line
        Assert.False(await _host.Send(new Go()));             // end of program

        await _host.Send(new AddBreak(_zone, "Early break", 0));
        var late = await _host.Send(new AddBreak(_zone, "Prize-giving", null));

        Assert.True(await _host.Send(new Go()));
        Assert.Equal(late, (await Status()).CurrentItem);
    }

    [Fact]
    public async Task The_status_counts_earlier_tracks_against_the_entry_max_time()
    {
        await SetUp();
        await _host.Send(new StepForward());
        await _host.Send(new Go());
        _host.Sound.Playing.Position = TimeSpan.FromSeconds(65);

        var status = await Status();

        Assert.Equal(TimeSpan.FromSeconds(60), status.Elapsed);          // 65 s minus the 5 s start
        Assert.Equal(TimeSpan.FromSeconds(90), status.EntryElapsed);     // plus the 30 s intro
        Assert.Equal(TimeSpan.FromSeconds(15), status.Remaining);
        Assert.False(status.IsOverMaxDuration);
    }

    [Fact]
    public async Task Missing_music_is_reported_and_GO_stays_on_the_cue()
    {
        await SetUp();
        _host.Media.Missing.Add(_soloMusic.ContentHash);
        var lines = (await _host.Query(new GetRunOrder(_zone))).Lines;
        await _host.Send(new CueProgramItem(lines[2].Item));

        await Assert.ThrowsAsync<AudioException>(() => _host.Send(new Go()));

        Assert.Equal(lines[2].Item, (await Status()).NextItem);
    }

    [Fact]
    public async Task Pause_resumes_and_playback_is_not_an_event_change()
    {
        await SetUp();
        _host.Session.MarkSaved("event.cueroster");
        var logged = _host.Session.RequireCurrent().ChangeLog.Entries.Count;

        await _host.Send(new Go());
        await _host.Send(new TogglePause());
        Assert.Equal(PlaybackState.Paused, (await Status()).State);
        await _host.Send(new TogglePause());
        Assert.Equal(PlaybackState.Playing, (await Status()).State);

        Assert.Equal(logged, _host.Session.RequireCurrent().ChangeLog.Entries.Count);
        Assert.False(_host.Session.HasUnsavedChanges);
    }

    [Fact]
    public async Task Opening_another_event_stops_the_music_and_starts_over()
    {
        await SetUp();
        await _host.Send(new Go());
        var intro = _host.Sound.Playing;

        await _host.Send(new CreateEvent("Høststevnet", null));

        Assert.True(intro.Disposed);
        Assert.Equal(PlaybackState.Idle, (await Status()).State);
        Assert.Null((await Status()).Zone);
    }
}

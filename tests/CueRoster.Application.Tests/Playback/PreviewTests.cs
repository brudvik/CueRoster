using CueRoster.Application.Events;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Application.Settings;
using CueRoster.Application.Teams;
using CueRoster.Domain;
using CueRoster.Domain.Teams;

namespace CueRoster.Application.Tests.Playback;

/// <summary>Listening ahead on headphones, apart from the show.</summary>
public sealed class PreviewTests
{
    private readonly TestHost _host = new();
    private EntryId _entry;
    private TrackId _track;

    private async Task SetUp()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        var team = await _host.Send(new RegisterTeam("Fjordbyen Drill", null));
        _entry = await _host.Send(new AddEntry(team, "Solo", null, null));
        _track = await _host.Send(new AttachTrack(_entry, "Solo", TestHost.Audio(90), null));
    }

    [Fact]
    public async Task A_section_previews_from_any_point_of_the_file_while_trimming()
    {
        await SetUp();
        await _host.Send(new SetPreviewDevice("USB Audio"));

        await _host.Send(new PreviewSection(_entry, _track, TimeSpan.FromSeconds(80), TimeSpan.FromSeconds(85)));

        var clip = Assert.Single(_host.Sound.Live);
        Assert.Equal(TimeSpan.FromSeconds(80), clip.Position);
        Assert.Equal(TimeSpan.FromSeconds(5), (await _host.Query(new GetPreviewStatus())).Length);
    }

    [Fact]
    public async Task Previewing_needs_a_chosen_output()
    {
        await SetUp();

        var error = await Assert.ThrowsAsync<DomainException>(() => _host.Send(new PreviewTrack(_entry, _track)));

        Assert.Equal(DomainErrorCode.PreviewOutputNeeded, error.Code);
    }

    [Fact]
    public async Task A_track_previews_on_its_own_output_without_touching_the_show()
    {
        await SetUp();
        await _host.Send(new SetPreviewDevice("USB Audio"));

        await _host.Send(new PreviewTrack(_entry, _track));

        Assert.Equal(1, _host.Sound.LastDevice);
        var status = await _host.Query(new GetPreviewStatus());
        Assert.Equal(("Fjordbyen Drill · Solo", true), (status.Title, status.IsPlaying));
        Assert.Equal(PlaybackState.Idle, (await _host.Query(new GetPlaybackStatus())).State);

        await _host.Send(new StopPreview());
        Assert.False((await _host.Query(new GetPreviewStatus())).IsPlaying);
    }

    [Fact]
    public async Task The_system_default_output_cannot_be_the_preview_while_the_show_uses_it()
    {
        await SetUp();
        await _host.Send(new SetPreviewDevice("Speakers")); // the default, which the show plays to

        var error = await Assert.ThrowsAsync<DomainException>(() => _host.Send(new PreviewTrack(_entry, _track)));

        Assert.Equal(DomainErrorCode.PreviewOutputNeeded, error.Code);
    }

    [Fact]
    public async Task The_show_output_cannot_double_as_the_preview_output()
    {
        await SetUp();
        await _host.Send(new SetAudioDevice("USB Audio"));
        await _host.Send(new SetPreviewDevice("USB Audio"));

        var error = await Assert.ThrowsAsync<DomainException>(() => _host.Send(new PreviewTrack(_entry, _track)));

        Assert.Equal(DomainErrorCode.PreviewOutputNeeded, error.Code);
    }

    [Fact]
    public async Task A_rehearsal_crossfade_brings_the_next_track_in_while_the_last_goes_out()
    {
        await SetUp();
        await _host.Send(new SetPreviewDevice("USB Audio"));
        await _host.Send(new PreviewSection(_entry, _track, TimeSpan.Zero, null));
        var first = Assert.Single(_host.Sound.Live);

        await _host.Send(new PreviewSection(_entry, _track, TimeSpan.FromSeconds(10), null, new PreviewFade(TimeSpan.FromSeconds(3), FadeCurve.Linear)));

        var second = _host.Sound.Live.Last();
        Assert.Equal((0f, 1f), (second.FadeStart, second.FadeTarget));     // comes in from silence
        Assert.Equal((true, 0f), (first.IsPlaying, first.FadeTarget));      // still heard while it goes out
        _host.Clock.Advance(TimeSpan.FromSeconds(3));
        _host.Preview.Tick();
        Assert.Equal(second, Assert.Single(_host.Sound.Live));
        Assert.True((await _host.Query(new GetPreviewStatus())).IsPlaying);
    }

    [Fact]
    public async Task A_rehearsal_end_fade_fades_the_preview_out()
    {
        await SetUp();
        await _host.Send(new SetPreviewDevice("USB Audio"));
        await _host.Send(new PreviewSection(_entry, _track, TimeSpan.FromSeconds(80), null));

        await _host.Send(new FadeOutPreview(new PreviewFade(TimeSpan.FromSeconds(4), FadeCurve.Linear)));

        Assert.Equal(0f, Assert.Single(_host.Sound.Live).FadeTarget);
    }
}

using CueRoster.Application.Display;
using CueRoster.Application.Events;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Application.Scheduling;
using CueRoster.Application.Teams;
using CueRoster.Application.Venues;
using CueRoster.Domain;

namespace CueRoster.Application.Tests.Playback;

/// <summary>Music in the warm-up area, on its own output.</summary>
public sealed class WarmUpTests
{
    private readonly TestHost _host = new();
    private EntryId _entry;
    private TrackId _track;

    private async Task SetUp()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        var zone = await _host.Send(new AddZone(await _host.Send(new AddHall("Hall A")), "Sone 1"));
        _entry = await _host.Send(new AddEntry(await _host.Send(new RegisterTeam("Fjordbyen", null)), "Show", null, null));
        _track = await _host.Send(new AttachTrack(_entry, "Show", TestHost.Audio(90), null));
        await _host.Send(new ScheduleEntry(zone, _entry, null));
        await _host.Send(new SelectPlaybackZone(zone));
    }

    [Fact]
    public async Task Warm_up_music_plays_on_its_own_output_and_shows_on_the_hall_screen()
    {
        await SetUp();
        await _host.Send(new SetWarmUpDevice("USB Audio"));

        await _host.Send(new PlayWarmUp(_entry, _track));

        Assert.Equal(1, _host.Sound.LastDevice);
        Assert.Equal(("Fjordbyen", true), ((await _host.Query(new GetWarmUpStatus())).Title, (await _host.Query(new GetWarmUpStatus())).IsPlaying));
        Assert.Equal(PlaybackState.Idle, (await _host.Query(new GetPlaybackStatus())).State);
        Assert.Equal("Fjordbyen", (await _host.Query(new GetHallDisplay()))!.WarmUp);

        await _host.Send(new StopWarmUp());
        Assert.Null((await _host.Query(new GetHallDisplay()))!.WarmUp);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Speakers")]   // the show's own output
    public async Task Without_a_separate_output_warm_up_is_refused(string? device)
    {
        await SetUp();
        await _host.Send(new SetWarmUpDevice(device));

        var error = await Assert.ThrowsAsync<DomainException>(() => _host.Send(new PlayWarmUp(_entry, _track)));

        Assert.Equal(DomainErrorCode.WarmUpOutputNeeded, error.Code);
    }
}

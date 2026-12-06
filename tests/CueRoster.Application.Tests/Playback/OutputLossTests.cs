using CueRoster.Application.Events;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Application.Scheduling;
using CueRoster.Application.Settings;
using CueRoster.Application.Teams;
using CueRoster.Application.Venues;
using CueRoster.Domain;

namespace CueRoster.Application.Tests.Playback;

/// <summary>A sound card that is unplugged, or missing, during the show.</summary>
public sealed class OutputLossTests
{
    private readonly TestHost _host = new();
    private ProgramItemId _first;

    private async Task SetUp()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        var zone = await _host.Send(new AddZone(await _host.Send(new AddHall("Hall A")), "Sone 1"));
        var team = await _host.Send(new RegisterTeam("Fjordbyen Drill", null));
        foreach (var title in new[] { "Åpning", "Solo" })
        {
            var entry = await _host.Send(new AddEntry(team, title, null, null));
            await _host.Send(new AttachTrack(entry, title, TestHost.Audio(60), null));
            var item = await _host.Send(new ScheduleEntry(zone, entry, null));
            _first = title == "Åpning" ? item : _first;
        }
    }

    private Task<PlaybackStatus> Status() => _host.Query(new GetPlaybackStatus());

    /// <summary>Lets the ticker run once, a little later.</summary>
    private void Tick()
    {
        _host.Clock.Advance(ShowPlayer.ReconnectInterval);
        _host.Player.Tick();
    }

    [Fact]
    public async Task Unplugging_stops_the_music_and_GO_restarts_the_cut_off_team_when_it_is_back()
    {
        await SetUp();
        await _host.Send(new SetAudioDevice("USB Audio"));
        await _host.Send(new Go());

        _host.Sound.IsAvailable = false;              // the USB plug comes out
        _host.Devices.Devices.Remove("USB Audio");
        Tick();

        var status = await Status();
        Assert.Equal((OutputState.Lost, "USB Audio", PlaybackState.Idle), (status.Output, status.OutputName, status.State));
        Assert.Equal(_first, status.NextItem);
        Assert.DoesNotContain(_host.Sound.Live, c => c.IsPlaying);
        await Assert.ThrowsAsync<AudioException>(() => _host.Send(new Go()));

        _host.Devices.Devices.AddRange(["HDMI", "USB Audio"]); // back, at a new position
        Tick();

        Assert.Equal(OutputState.Ready, (await Status()).Output);
        Assert.Equal(2, _host.Sound.LastDevice);
        Assert.True(await _host.Send(new Go()));
        var after = await Status();
        Assert.Equal((_first, PlaybackState.Playing), (after.CurrentItem, after.State));
    }

    [Fact]
    public async Task A_missing_device_is_not_replaced_by_the_speakers_until_the_operator_says_so()
    {
        await SetUp();
        _host.Devices.Devices.Remove("USB Audio");

        await _host.Send(new SetAudioDevice("USB Audio"));
        Assert.Equal(OutputState.Lost, (await Status()).Output);
        Assert.Equal(0, _host.Sound.OpenCount);

        await _host.Send(new UseFallbackOutput());
        Assert.Equal((OutputState.Fallback, (int?)null), ((await Status()).Output, _host.Sound.LastDevice));
        await _host.Send(new Go());

        // Back while a track plays: stay on the fallback until it has finished.
        _host.Devices.Devices.Add("USB Audio");
        Tick();
        Assert.Equal(OutputState.Fallback, (await Status()).Output);

        await _host.Send(new StopPlayback(TimeSpan.Zero));
        Tick();
        Assert.Equal((OutputState.Ready, (int?)1), ((await Status()).Output, _host.Sound.LastDevice));
    }

    [Fact]
    public async Task No_sound_card_at_all_is_reported_and_found_when_one_appears()
    {
        await SetUp();
        _host.Sound.OpenFails = true;

        await _host.Send(new SetAudioDevice(null));
        Assert.Equal((OutputState.Lost, (string?)null), ((await Status()).Output, (await Status()).OutputName));

        _host.Sound.OpenFails = false;
        Tick();
        Assert.Equal(OutputState.Ready, (await Status()).Output);
    }
}

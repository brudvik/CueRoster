using CueRoster.Application.Events;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Application.Settings;
using CueRoster.Application.Venues;

namespace CueRoster.Application.Tests.Playback;

/// <summary>This computer's settings: favorites, sound output and the remembered zone.</summary>
public sealed class MachineSettingsTests
{
    private readonly TestHost _host = new();

    [Fact]
    public async Task Machine_favorites_can_be_added_renamed_played_and_removed_without_touching_the_event()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        var logged = _host.Session.RequireCurrent().ChangeLog.Entries.Count;

        var id = await _host.Send(new AddMachineFavorite("Oppvarming", TestHost.Audio(90)));
        await _host.Send(new RenameMachineFavorite(id, "Oppvarmingsmusikk"));
        await _host.Send(new PlayMachineFavorite(id));

        var status = await _host.Query(new GetPlaybackStatus());
        Assert.Equal("Oppvarmingsmusikk", status.Title);
        Assert.Equal(PlaybackSource.Favorite, status.Source);
        Assert.Equal(logged, _host.Session.RequireCurrent().ChangeLog.Entries.Count);

        await _host.Send(new RemoveMachineFavorite(id));
        Assert.Empty((await _host.Query(new GetMachineSettings())).Favorites);
    }

    [Fact]
    public async Task The_sound_output_is_chosen_by_name_and_used_for_the_next_track()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        await _host.Send(new SetAudioDevice("USB Audio"));
        var id = await _host.Send(new AddMachineFavorite("Pause", TestHost.Audio(30)));

        await _host.Send(new PlayMachineFavorite(id));

        Assert.Equal(1, _host.Sound.LastDevice);
        Assert.Equal("USB Audio", _host.Settings.Current.AudioDevice);
    }

    [Fact]
    public void An_unplugged_device_falls_back_to_the_system_default() =>
        Assert.Null(MachineSettingsHandler.ResolveDevice(new FakeDevices(), "Gone"));

    [Fact]
    public async Task The_zone_this_computer_runs_is_remembered_per_event()
    {
        var evt = await _host.Send(new CreateEvent("Vårstevnet", null));
        var hall = await _host.Send(new AddHall("Hall A"));
        await _host.Send(new AddZone(hall, "Sone 1"));
        var second = await _host.Send(new AddZone(hall, "Sone 2"));

        await _host.Send(new SelectPlaybackZone(second));

        Assert.Equal(second, _host.Settings.Current.ZoneByEvent[evt]);
    }

    [Fact]
    public async Task Language_theme_and_operator_name_are_kept()
    {
        await _host.Send(new SetLanguage("nb"));
        await _host.Send(new SetThemePreference("dark"));
        await _host.Send(new SetOperatorNamePreference("Kari"));

        var settings = await _host.Query(new GetMachineSettings());
        Assert.Equal(("nb", "dark", "Kari"), (settings.Language, settings.Theme, settings.OperatorName));
    }

    [Fact]
    public async Task Advanced_features_are_hidden_on_a_new_computer_and_the_choice_is_kept()
    {
        Assert.False((await _host.Query(new GetMachineSettings())).ShowAdvanced);

        await _host.Send(new SetShowAdvanced(true));

        Assert.True(_host.Settings.Current.ShowAdvanced);
    }
}

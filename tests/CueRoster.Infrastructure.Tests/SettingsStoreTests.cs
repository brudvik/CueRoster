using CueRoster.Application.Settings;
using CueRoster.Domain;
using CueRoster.Domain.Music;
using CueRoster.Infrastructure.Settings;

namespace CueRoster.Infrastructure.Tests;

/// <summary>The local settings file.</summary>
public sealed class SettingsStoreTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Settings_survive_a_save_and_load()
    {
        var path = Path.Combine(_temp.Path, "settings.json");
        var asset = new AudioAsset(new string('a', 64), "Pausemusikk æøå.mp3", TimeSpan.FromSeconds(95.5));
        var settings = new MachineSettings(
            "nb", "dark", "USB Audio", "Kari",
            [new MachineFavorite(FavoriteId.New(), "Pause", asset)],
            new Dictionary<EventId, ZoneId> { [EventId.New()] = ZoneId.New() },
            PresenterKeys: true,
            ShareLiveStatus: true) { ShowAdvanced = true };

        new JsonMachineSettingsStore(path).Save(settings);
        var loaded = new JsonMachineSettingsStore(path).Load();

        Assert.Equal((settings.Language, settings.Theme, settings.AudioDevice, settings.OperatorName),
            (loaded.Language, loaded.Theme, loaded.AudioDevice, loaded.OperatorName));
        Assert.Equal(settings.Favorites, loaded.Favorites);
        Assert.Equal(settings.ZoneByEvent, loaded.ZoneByEvent);
        Assert.Equal((true, true, true), (loaded.PresenterKeys, loaded.ShareLiveStatus, loaded.ShowAdvanced));
    }

    [Fact]
    public void A_file_from_before_the_advanced_switch_shows_advanced_only_when_outputs_are_set_up()
    {
        var plain = Path.Combine(_temp.Path, "plain.json");
        var withLtc = Path.Combine(_temp.Path, "ltc.json");
        File.WriteAllText(plain, """{ "Version": 1, "Theme": "dark" }""");
        File.WriteAllText(withLtc, """{ "Version": 1, "Outputs": { "Osc": [], "Midi": [], "Ltc": { "Enabled": true, "Fps": 25, "Level": 0.5 } } }""");

        Assert.False(new JsonMachineSettingsStore(plain).Load().ShowAdvanced);
        Assert.True(new JsonMachineSettingsStore(withLtc).Load().ShowAdvanced);
    }

    [Fact]
    public void A_missing_file_gives_defaults()
    {
        var loaded = new JsonMachineSettingsStore(Path.Combine(_temp.Path, "none.json")).Load();

        Assert.Same(MachineSettings.Default, loaded);
    }

    [Fact]
    public void A_damaged_file_gives_defaults_and_is_set_aside()
    {
        var path = Path.Combine(_temp.Path, "settings.json");
        File.WriteAllText(path, "{ not json");

        var loaded = new JsonMachineSettingsStore(path).Load();

        Assert.Same(MachineSettings.Default, loaded);
        Assert.True(File.Exists(path + ".bad"));
    }
}

/// <summary>The recovery files.</summary>
public sealed class RecoveryStoreTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void A_recovery_point_survives_and_can_be_deleted()
    {
        var store = new CueRoster.Infrastructure.Documents.JsonRecoveryStore(_temp.Path);
        var evt = CompetitionEvent.Create("Vårstevnet");
        var zone = ZoneId.New();
        var point = new CueRoster.Application.Persistence.RecoveryPoint(
            evt.ToSnapshot(), "C:/stevner/vår.cueroster", DateTimeOffset.Now, zone, null);

        store.Save(point);
        File.WriteAllText(Path.Combine(_temp.Path, "broken.json"), "{");
        var loaded = Assert.Single(store.LoadAll());

        Assert.Equal(("Vårstevnet", point.FilePath, zone), (loaded.Event.Name, loaded.FilePath, loaded.Zone));

        store.Delete(evt.Id);
        Assert.Empty(store.LoadAll());
    }
}

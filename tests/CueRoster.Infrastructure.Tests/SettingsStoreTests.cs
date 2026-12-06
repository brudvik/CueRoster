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
            new Dictionary<EventId, ZoneId> { [EventId.New()] = ZoneId.New() });

        new JsonMachineSettingsStore(path).Save(settings);
        var loaded = new JsonMachineSettingsStore(path).Load();

        Assert.Equal((settings.Language, settings.Theme, settings.AudioDevice, settings.OperatorName),
            (loaded.Language, loaded.Theme, loaded.AudioDevice, loaded.OperatorName));
        Assert.Equal(settings.Favorites, loaded.Favorites);
        Assert.Equal(settings.ZoneByEvent, loaded.ZoneByEvent);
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

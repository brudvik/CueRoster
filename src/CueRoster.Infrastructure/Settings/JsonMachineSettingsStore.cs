using CueRoster.Application.Outputs;
using CueRoster.Application.Teams;
using CueRoster.Application.Playback;
using System.Text.Json;
using CueRoster.Application.Settings;
using CueRoster.Domain;
using CueRoster.Domain.Music;

namespace CueRoster.Infrastructure.Settings;

/// <summary>
/// Keeps <see cref="MachineSettings"/> in a small JSON file in the user's
/// local application data, next to the media store.
/// </summary>
/// <remarks>
/// The file has its own plain records (<see cref="SettingsFile"/>) so the
/// format does not change when domain types do. A damaged file is set aside
/// as <c>settings.json.bad</c> and defaults are used: losing a language
/// choice must never stop the app from starting on the day of a show.
/// </remarks>
/// <param name="path">The settings file.</param>
public sealed class JsonMachineSettingsStore(string path) : IMachineSettingsStore
{
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly object _gate = new();

    /// <summary>Gets the standard location: LocalApplicationData/CueRoster/settings.json.</summary>
    public static string DefaultPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CueRoster", "settings.json");

    /// <inheritdoc />
    public MachineSettings Load()
    {
        lock (_gate)
        {
            if (!File.Exists(path))
            {
                return MachineSettings.Default;
            }

            try
            {
                var file = JsonSerializer.Deserialize<SettingsFile>(File.ReadAllText(path), Json);
                return file is null ? MachineSettings.Default : ToSettings(file);
            }
            catch (Exception ex) when (ex is JsonException or DomainException or IOException or ArgumentException or OverflowException)
            {
                SetAside();
                return MachineSettings.Default;
            }
        }
    }

    /// <inheritdoc />
    public void Save(MachineSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        lock (_gate)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            var temp = path + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(ToFile(settings), Json));
            File.Move(temp, path, overwrite: true);
        }
    }

    private void SetAside()
    {
        try
        {
            File.Move(path, path + ".bad", overwrite: true);
        }
        catch (IOException)
        {
            // If even that fails, the defaults are still used; nothing more to do.
        }
    }

    private static MachineSettings ToSettings(SettingsFile file) =>
        new(
            file.Language,
            file.Theme,
            Device(file.AudioDevice),
            file.OperatorName,
            (file.Favorites ?? [])
                .Select(f => new MachineFavorite(
                    new FavoriteId(f.Id),
                    f.Title,
                    new AudioAsset(f.ContentHash, f.FileName, TimeSpan.FromMilliseconds(f.DurationMs))
                    {
                        Loudness = f is { Loudness: { } lufs, Peak: { } peak } ? Loudness.Create(lufs, peak) : null,
                    }))
                .ToList(),
            (file.ZoneByEvent ?? []).ToDictionary(z => new EventId(z.Key), z => new ZoneId(z.Value)),
            file.NormalizeLoudness ?? true,
            Device(file.PreviewDevice),
            file.PresenterKeys ?? false,
            file.ShareLiveStatus ?? false)
        {
            // Clamped: a hand-edited file must never blast the hall at +40 dB.
            WarmUpDevice = Device(file.WarmUpDevice),
            CheckForUpdates = file.CheckForUpdates ?? true,
            Equalizer = new Equalizer(file.EqLow ?? 0, file.EqMid ?? 0, file.EqHigh ?? 0).Clamped(),
            MasterVolume = file.MasterVolume is { } volume && double.IsFinite(volume)
                ? Math.Clamp(volume, 0, ShowPlayer.MaxMasterVolume)
                : 1,
            Outputs = (file.Outputs ?? ShowOutputs.None).Clean() is var outputs
                ? outputs with { Ltc = outputs.Ltc with { Device = Device(outputs.Ltc.Device) } }
                : ShowOutputs.None,
            SequenceTemplates = [.. (file.SequenceTemplates ?? []).Where(t => t is not null).Take(SequenceTemplate.MaxTemplates).Select(t => t.Clean())],

            // A computer from before the switch keeps the advanced features
            // in view when it has show outputs set up, so nothing it uses
            // disappears after an update.
            ShowAdvanced = file.ShowAdvanced ?? UsesOutputs(file.Outputs),
        };

    private static bool UsesOutputs(ShowOutputs? outputs) =>
        outputs is not null && (outputs.Osc.Count > 0 || outputs.Midi.Count > 0 || outputs.Ltc.Enabled);

    /// <summary>
    /// A stored device name up to its first null character. Earlier builds
    /// could store the rest of another device's name after it.
    /// </summary>
    private static string? Device(string? name) =>
        name?.IndexOf('\0', StringComparison.Ordinal) is >= 0 and var end ? name[..end] : name;

    private static SettingsFile ToFile(MachineSettings settings) =>
        new()
        {
            Language = settings.Language,
            Theme = settings.Theme,
            AudioDevice = settings.AudioDevice,
            OperatorName = settings.OperatorName,
            Favorites = settings.Favorites
                .Select(f => new FavoriteRecord
                {
                    Id = f.Id.Value,
                    Title = f.Title,
                    ContentHash = f.Asset.ContentHash,
                    FileName = f.Asset.FileName,
                    DurationMs = (long)f.Asset.Duration.TotalMilliseconds,
                    Loudness = f.Asset.Loudness?.Integrated,
                    Peak = f.Asset.Loudness?.Peak,
                })
                .ToList(),
            ZoneByEvent = settings.ZoneByEvent.ToDictionary(z => z.Key.Value, z => z.Value.Value),
            NormalizeLoudness = settings.NormalizeLoudness,
            PreviewDevice = settings.PreviewDevice,
            PresenterKeys = settings.PresenterKeys,
            ShareLiveStatus = settings.ShareLiveStatus,
            WarmUpDevice = settings.WarmUpDevice,
            CheckForUpdates = settings.CheckForUpdates,
            EqLow = settings.Equalizer.Low,
            EqMid = settings.Equalizer.Mid,
            EqHigh = settings.Equalizer.High,
            MasterVolume = settings.MasterVolume,
            Outputs = settings.Outputs,
            SequenceTemplates = [.. settings.SequenceTemplates],
            ShowAdvanced = settings.ShowAdvanced,
        };

    /// <summary>The settings file as stored.</summary>
    internal sealed class SettingsFile
    {
        public int Version { get; set; } = 1;

        public string? Language { get; set; }

        public string? Theme { get; set; }

        public string? AudioDevice { get; set; }

        public string? OperatorName { get; set; }

        public List<FavoriteRecord>? Favorites { get; set; }

        public Dictionary<Guid, Guid>? ZoneByEvent { get; set; }

        public bool? NormalizeLoudness { get; set; }

        public string? PreviewDevice { get; set; }

        public bool? PresenterKeys { get; set; }

        public bool? ShareLiveStatus { get; set; }

        public string? WarmUpDevice { get; set; }

        public bool? CheckForUpdates { get; set; }

        public double? EqLow { get; set; }

        public double? EqMid { get; set; }

        public double? EqHigh { get; set; }

        public double? MasterVolume { get; set; }

        public ShowOutputs? Outputs { get; set; }

        public List<SequenceTemplate>? SequenceTemplates { get; set; }

        public bool? ShowAdvanced { get; set; }
    }

    /// <summary>A machine favorite as stored.</summary>
    internal sealed class FavoriteRecord
    {
        public Guid Id { get; set; }

        public string Title { get; set; } = string.Empty;

        public string ContentHash { get; set; } = string.Empty;

        public string FileName { get; set; } = string.Empty;

        public long DurationMs { get; set; }

        public double? Loudness { get; set; }

        public double? Peak { get; set; }
    }
}

using CueRoster.Domain;
using CueRoster.Domain.Music;

namespace CueRoster.Application.Settings;

/// <summary>
/// Settings that belong to this computer, not to an event: language, mode,
/// sound output, the operator's name, the machine's own favorites and which
/// zone this computer ran in each event. Stored locally, never in a
/// <c>.cueroster</c> file and never in the change log.
/// </summary>
/// <param name="Language">"en", "nb" or <see langword="null"/> to follow the operating system.</param>
/// <param name="Theme">"light", "dark" or <see langword="null"/> to follow the operating system.</param>
/// <param name="AudioDevice">
/// The sound output's name, or <see langword="null"/> for the system default.
/// Stored by name because device numbers change when devices are plugged in.
/// </param>
/// <param name="OperatorName">The name last used at the controls, offered again next time.</param>
/// <param name="Favorites">Music always at hand on this computer, whatever event is open.</param>
/// <param name="ZoneByEvent">The zone this computer ran, per event, so reopening an event picks it again.</param>
/// <param name="NormalizeLoudness">Whether music plays at a common loudness.</param>
/// <param name="PreviewDevice">The sound output for listening ahead (headphones), or <see langword="null"/> for none.</param>
/// <param name="PresenterKeys">Whether Page Down is GO and Page Up steps back, for a wireless presenter clicker.</param>
/// <param name="ShareLiveStatus">Whether what plays is announced on the local network, for hall screens on other computers.</param>
public sealed record MachineSettings(
    string? Language,
    string? Theme,
    string? AudioDevice,
    string? OperatorName,
    IReadOnlyList<MachineFavorite> Favorites,
    IReadOnlyDictionary<EventId, ZoneId> ZoneByEvent,
    bool NormalizeLoudness = true,
    string? PreviewDevice = null,
    bool PresenterKeys = false,
    bool ShareLiveStatus = false)
{
    /// <summary>Gets the equaliser on the show output; flat when never set.</summary>
    public Playback.Equalizer Equalizer { get; init; } = Playback.Equalizer.Flat;

    /// <summary>Gets whether CueRoster asks GitHub for a newer version at start (no personal data is sent).</summary>
    public bool CheckForUpdates { get; init; } = true;

    /// <summary>Gets the sound output of the warm-up area, or <see langword="null"/> for none.</summary>
    public string? WarmUpDevice { get; init; }

    /// <summary>Gets the master volume of the show output (1 is unchanged).</summary>
    public double MasterVolume { get; init; } = 1;

    /// <summary>Gets where this computer sends its show signals (lighting desks, mixers, timecode).</summary>
    public CueRoster.Application.Outputs.ShowOutputs Outputs { get; init; } = CueRoster.Application.Outputs.ShowOutputs.None;

    /// <summary>
    /// Gets whether the advanced features are shown: show outputs (OSC, MIDI,
    /// timecode), standing by for another computer and cue points in
    /// sequences. Off for a new computer, so a first-time volunteer sees only
    /// what a show needs; what is set up keeps working while hidden.
    /// </summary>
    public bool ShowAdvanced { get; init; }

    /// <summary>Gets the sequence templates kept on this computer.</summary>
    public IReadOnlyList<Teams.SequenceTemplate> SequenceTemplates { get; init; } = [];

    /// <summary>Gets the settings of a computer that has never saved any.</summary>
    public static MachineSettings Default { get; } =
        new(null, null, null, null, [], new Dictionary<EventId, ZoneId>());
}

/// <summary>A favorite stored on this computer.</summary>
/// <param name="Id">The favorite's identity.</param>
/// <param name="Title">The title shown.</param>
/// <param name="Asset">The music, kept in this computer's media store.</param>
public sealed record MachineFavorite(FavoriteId Id, string Title, AudioAsset Asset);

/// <summary>Reads and writes <see cref="MachineSettings"/>.</summary>
public interface IMachineSettingsStore
{
    /// <summary>Reads the settings; returns <see cref="MachineSettings.Default"/> when none are saved or the file is damaged.</summary>
    /// <returns>The settings.</returns>
    MachineSettings Load();

    /// <summary>Writes the settings.</summary>
    /// <param name="settings">The settings to keep.</param>
    void Save(MachineSettings settings);
}

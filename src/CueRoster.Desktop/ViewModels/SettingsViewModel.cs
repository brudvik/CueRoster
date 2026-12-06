using CueRoster.Application.Playback;
using CueRoster.Application.Settings;
using CueRoster.Application.Updates;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

/// <summary>One choice in a settings list.</summary>
/// <param name="Value">The stored value, or <see langword="null"/> for "follow the system".</param>
/// <param name="Label">The translated label.</param>
public sealed record SettingChoice(string? Value, string Label);

/// <summary>
/// The settings on the File page: language, light or dark mode and the sound
/// output. They belong to this computer and are saved at once. Testing the
/// outputs is in <c>SettingsViewModel.Outputs.cs</c>.
/// </summary>
public sealed partial class SettingsViewModel : PageViewModel
{
    private readonly IAudioDevices _devices;
    private readonly Action<ThemeChoice> _applyTheme;
    private SettingChoice? _language;
    private SettingChoice? _theme;
    private SettingChoice? _device;
    private SettingChoice? _previewDevice;
    private SettingChoice? _warmUpDevice;
    private bool _loading;
    private bool _restartNeeded;
    private bool _normalize = true;
    private bool _presenterKeys;
    private bool _shareLiveStatus;
    private bool _checkForUpdates = true;

    /// <summary>Creates the settings.</summary>
    /// <param name="context">Dispatcher and dialogs.</param>
    /// <param name="devices">Lists the sound outputs.</param>
    /// <param name="applyTheme">Switches light and dark mode at once.</param>
    public SettingsViewModel(UiContext context, IAudioDevices devices, Action<ThemeChoice> applyTheme)
        : base(context)
    {
        _devices = devices;
        _applyTheme = applyTheme;
        Languages = [new(null, Localizer.Get("Settings_System")), new("en", "English"), new("nb", "Norsk (bokmål)")];
        Themes =
        [
            new(null, Localizer.Get("Settings_System")),
            new("light", Localizer.Get("Cmd_Light")),
            new("dark", Localizer.Get("Cmd_Dark")),
        ];
        CreateOutputChecks();
    }

    /// <summary>Gets the languages.</summary>
    public IReadOnlyList<SettingChoice> Languages { get; }

    /// <summary>Gets the modes.</summary>
    public IReadOnlyList<SettingChoice> Themes { get; }

    /// <summary>Gets the sound outputs, the system default first.</summary>
    public List<SettingChoice> Devices { get; private set; } = [];

    /// <summary>Gets the outputs for previewing, "none" first.</summary>
    public List<SettingChoice> PreviewDevices { get; private set; } = [];

    /// <summary>Gets or sets the preview output (headphones); it must differ from the show's output.</summary>
    public SettingChoice? PreviewDevice
    {
        get => _previewDevice;
        set
        {
            if (SetProperty(ref _previewDevice, value) && !_loading && value is not null)
            {
                _ = Context.RunAsync(() => Context.Send(new SetPreviewDevice(value.Value)));
            }
        }
    }

    /// <summary>Gets the outputs for the warm-up area, "none" first.</summary>
    public List<SettingChoice> WarmUpDevices { get; private set; } = [];

    /// <summary>Gets or sets the warm-up area's output; it must differ from the show's output.</summary>
    public SettingChoice? WarmUpDevice
    {
        get => _warmUpDevice;
        set
        {
            if (SetProperty(ref _warmUpDevice, value) && !_loading && value is not null)
            {
                _ = Context.RunAsync(() => Context.Send(new SetWarmUpDevice(value.Value)));
            }
        }
    }

    /// <summary>Gets whether a changed language needs a restart to show.</summary>
    public bool RestartNeeded
    {
        get => _restartNeeded;
        private set => SetProperty(ref _restartNeeded, value);
    }

    /// <summary>Gets or sets the language; shown from the next start.</summary>
    public SettingChoice? Language
    {
        get => _language;
        set
        {
            if (SetProperty(ref _language, value) && !_loading && value is not null)
            {
                RestartNeeded = true;
                _ = Context.RunAsync(() => Context.Send(new SetLanguage(value.Value)));
            }
        }
    }

    /// <summary>Gets or sets light or dark mode; applied at once.</summary>
    public SettingChoice? Theme
    {
        get => _theme;
        set
        {
            if (SetProperty(ref _theme, value) && !_loading && value is not null)
            {
                _applyTheme(ToThemeChoice(value.Value));
                _ = Context.RunAsync(() => Context.Send(new SetThemePreference(value.Value)));
            }
        }
    }

    /// <summary>Gets or sets the sound output; the player switches at once.</summary>
    public SettingChoice? Device
    {
        get => _device;
        set
        {
            if (SetProperty(ref _device, value) && !_loading && value is not null)
            {
                _ = Context.RunAsync(() => Context.Send(new SetAudioDevice(value.Value)));
            }
        }
    }

    /// <summary>Gets or sets whether music plays at a common loudness; the player follows at once.</summary>
    public bool NormalizeLoudness
    {
        get => _normalize;
        set
        {
            if (SetProperty(ref _normalize, value) && !_loading)
            {
                _ = Context.RunAsync(() => Context.Send(new SetNormalizeLoudness(value)));
            }
        }
    }

    /// <summary>Gets or sets whether Page Down is GO and Page Up steps back (a presenter clicker sends these keys).</summary>
    public bool PresenterKeys
    {
        get => _presenterKeys;
        set
        {
            if (SetProperty(ref _presenterKeys, value) && !_loading)
            {
                _ = Context.RunAsync(() => Context.Send(new SetPresenterKeys(value)));
            }
        }
    }

    /// <summary>Gets or sets whether this computer's hall screen is shared on the local network.</summary>
    public bool ShareLiveStatus
    {
        get => _shareLiveStatus;
        set
        {
            if (SetProperty(ref _shareLiveStatus, value) && !_loading)
            {
                _ = Context.RunAsync(() => Context.Send(new SetShareLiveStatus(value)));
            }
        }
    }

    /// <summary>Gets or sets whether CueRoster looks for new versions by itself.</summary>
    public bool CheckForUpdates
    {
        get => _checkForUpdates;
        set
        {
            if (SetProperty(ref _checkForUpdates, value) && !_loading)
            {
                _ = Context.RunAsync(() => Context.Send(new SetCheckForUpdates(value)));
            }
        }
    }

    /// <summary>Converts a stored mode to a <see cref="ThemeChoice"/>.</summary>
    /// <param name="value">"light", "dark" or <see langword="null"/>.</param>
    /// <returns>The choice.</returns>
    public static ThemeChoice ToThemeChoice(string? value) => value switch
    {
        "light" => ThemeChoice.Light,
        "dark" => ThemeChoice.Dark,
        _ => ThemeChoice.System,
    };

    /// <summary>Shows a mode chosen elsewhere (the View tab) without saving it again.</summary>
    /// <param name="value">"light", "dark" or <see langword="null"/>.</param>
    public void ShowTheme(string? value)
    {
        _loading = true;
        Theme = Themes.First(t => t.Value == value);
        _loading = false;
    }

    /// <inheritdoc />
    public override async Task RefreshAsync(bool hasEvent)
    {
        var settings = await Context.Query(new GetMachineSettings()).ConfigureAwait(true);
        _loading = true;
        try
        {
            Devices = [new(null, Localizer.Get("Settings_DefaultDevice")), .. _devices.GetPlaybackDevices().Select(d => new SettingChoice(d, d))];
            OnPropertyChanged(nameof(Devices));
            PreviewDevices = [new(null, Localizer.Get("Settings_NoPreview")), .. Devices.Skip(1)];
            OnPropertyChanged(nameof(PreviewDevices));
            PreviewDevice = PreviewDevices.FirstOrDefault(d => d.Value == settings.PreviewDevice) ?? PreviewDevices[0];
            WarmUpDevices = [new(null, Localizer.Get("Settings_NoWarmUp")), .. Devices.Skip(1)];
            OnPropertyChanged(nameof(WarmUpDevices));
            WarmUpDevice = WarmUpDevices.FirstOrDefault(d => d.Value == settings.WarmUpDevice) ?? WarmUpDevices[0];
            Language = Languages.FirstOrDefault(l => l.Value == settings.Language) ?? Languages[0];
            Theme = Themes.FirstOrDefault(t => t.Value == settings.Theme) ?? Themes[0];
            Device = Devices.FirstOrDefault(d => d.Value == settings.AudioDevice) ?? Devices[0];
            NormalizeLoudness = settings.NormalizeLoudness;
            PresenterKeys = settings.PresenterKeys;
            ShareLiveStatus = settings.ShareLiveStatus;
            CheckForUpdates = settings.CheckForUpdates;
            ShowAdvanced = settings.ShowAdvanced;
        }
        finally
        {
            _loading = false;
        }
    }
}

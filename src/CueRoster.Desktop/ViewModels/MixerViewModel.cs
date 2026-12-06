using System.Globalization;
using Avalonia.Threading;
using CueRoster.Application.Playback;
using CueRoster.Application.Settings;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

/// <summary>A ready-made equaliser setting for a common kind of hall.</summary>
/// <param name="Name">The translated name.</param>
/// <param name="Equalizer">The bands.</param>
public sealed record EqualizerPreset(string Name, Equalizer Equalizer);

/// <summary>
/// The sound section of the playback panel: master volume and the three-band
/// equaliser of this computer's show output, with presets for common halls.
/// Changes are heard at once and saved on this computer.
/// </summary>
public sealed class MixerViewModel : ViewModelBase
{
    /// <summary>The lowest master volume on the slider, in dB; the bottom means silent.</summary>
    public const double MinVolumeDb = -40;

    /// <summary>The highest master volume on the slider, in dB (twice the amplitude).</summary>
    public const double MaxVolumeDb = 6;

    private readonly UiContext _context;
    private readonly DispatcherTimer _send;
    private double _low, _mid, _high, _volumeDb;
    private bool _loading;

    /// <summary>Creates the section and loads the saved settings.</summary>
    /// <param name="context">Dispatcher and dialogs.</param>
    public MixerViewModel(UiContext context)
    {
        _context = context;
        // A slider sends many values while it is dragged: wait for a pause
        // before saving, but never so long that the change is not heard at once.
        _send = new DispatcherTimer(TimeSpan.FromMilliseconds(80), DispatcherPriority.Background, (_, _) => Send());
        Presets =
        [
            new(Localizer.Get("Eq_Flat"), Equalizer.Flat),
            new(Localizer.Get("Eq_Boomy"), new Equalizer(-5, 0, 2)),
            new(Localizer.Get("Eq_SmallSpeakers"), new Equalizer(4, 0, 2)),
            new(Localizer.Get("Eq_Harsh"), new Equalizer(0, -2, -4)),
            new(Localizer.Get("Eq_Punch"), new Equalizer(3, -1, 1)),
        ];
        ResetCommand = new RelayCommand(() =>
        {
            ApplyPreset(Presets[0].Equalizer);
            VolumeDb = 0;
            return Task.CompletedTask;
        });
        _ = context.RunAsync(LoadAsync);
    }

    /// <summary>Gets the presets.</summary>
    public IReadOnlyList<EqualizerPreset> Presets { get; }

    /// <summary>Gets or sets the preset that matches the bands; choosing one sets them.</summary>
    public EqualizerPreset? SelectedPreset
    {
        get => Presets.FirstOrDefault(p => p.Equalizer == Current);
        set
        {
            if (value is not null)
            {
                ApplyPreset(value.Equalizer);
            }
        }
    }

    /// <summary>Gets or sets the bass, in dB.</summary>
    public double Low { get => _low; set => SetBand(ref _low, value, nameof(LowText)); }

    /// <summary>Gets or sets the middle, in dB.</summary>
    public double Mid { get => _mid; set => SetBand(ref _mid, value, nameof(MidText)); }

    /// <summary>Gets or sets the treble, in dB.</summary>
    public double High { get => _high; set => SetBand(ref _high, value, nameof(HighText)); }

    /// <summary>Gets the bass as text, such as "+3 dB".</summary>
    public string LowText => Db(_low);

    /// <summary>Gets the middle as text.</summary>
    public string MidText => Db(_mid);

    /// <summary>Gets the treble as text.</summary>
    public string HighText => Db(_high);

    /// <summary>Gets or sets the master volume in dB, <see cref="MinVolumeDb"/> (silent) to <see cref="MaxVolumeDb"/>.</summary>
    public double VolumeDb
    {
        get => _volumeDb;
        set
        {
            if (SetProperty(ref _volumeDb, Math.Round(Math.Clamp(value, MinVolumeDb, MaxVolumeDb), 1)))
            {
                OnPropertyChanged(nameof(VolumeText));
                Changed();
            }
        }
    }

    /// <summary>Gets the master volume as text: "0 dB", "−6 dB" or "Silent".</summary>
    public string VolumeText => _volumeDb <= MinVolumeDb ? Localizer.Get("Mixer_Muted") : Db(_volumeDb);

    /// <summary>Gets whether anything differs from flat at 0 dB, to mark the section as in use.</summary>
    public bool IsActive => !Current.IsFlat || _volumeDb != 0;

    /// <summary>Gets the command that sets everything back to flat at 0 dB.</summary>
    public RelayCommand ResetCommand { get; }

    private Equalizer Current => new(_low, _mid, _high);

    private async Task LoadAsync()
    {
        var settings = await _context.Query(new GetMachineSettings()).ConfigureAwait(true);
        _loading = true;
        try
        {
            ApplyPreset(settings.Equalizer);
            VolumeDb = settings.MasterVolume <= 0 ? MinVolumeDb : 20 * Math.Log10(settings.MasterVolume);
        }
        finally
        {
            _loading = false;
        }
    }

    private void ApplyPreset(Equalizer equalizer)
    {
        (Low, Mid, High) = (equalizer.Low, equalizer.Mid, equalizer.High);
    }

    private void SetBand(ref double band, double value, string text)
    {
        // Half a dB is the smallest step anyone hears; it also keeps presets matching.
        if (SetProperty(ref band, Math.Round(Math.Clamp(value, -Equalizer.Limit, Equalizer.Limit) * 2) / 2))
        {
            OnPropertyChanged(text);
            OnPropertyChanged(nameof(SelectedPreset));
            Changed();
        }
    }

    private void Changed()
    {
        OnPropertyChanged(nameof(IsActive));
        if (!_loading)
        {
            _send.Stop();
            _send.Start();
        }
    }

    private void Send()
    {
        _send.Stop();
        var volume = _volumeDb <= MinVolumeDb ? 0 : Math.Pow(10, _volumeDb / 20);
        _ = _context.RunAsync(() => _context.Send(new SetMixer(Current, volume)));
    }

    private static string Db(double db) =>
        db == 0 ? "0 dB" : $"{(db > 0 ? "+" : "−")}{Math.Abs(db).ToString("0.#", Localizer.Culture)} dB";
}

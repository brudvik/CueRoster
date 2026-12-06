using System.Collections.ObjectModel;
using Avalonia.Threading;
using CueRoster.Application.Outputs;
using CueRoster.Application.Playback;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels.Outputs;

/// <summary>
/// The show outputs window: this computer's OSC and MIDI receivers and its
/// timecode, a test per receiver, and the latest signals. Changes are stored
/// on their own shortly after the last edit.
/// </summary>
public sealed partial class OutputsViewModel : ViewModelBase
{
    private static readonly int[] FrameRates = [24, 25, 30];
    private readonly UiContext _context;
    private readonly IAudioDevices _devices;
    private readonly DispatcherTimer _saveTimer;
    private bool _loading;
    private bool _ltcEnabled;
    private string? _ltcDevice;
    private int _ltcFpsIndex = 1;
    private bool _ltcHourPerEntry = true;
    private double _ltcLevel = 0.5;

    /// <summary>Creates the window's content.</summary>
    /// <param name="context">Dispatcher and dialogs.</param>
    /// <param name="devices">The sound outputs, for timecode.</param>
    public OutputsViewModel(UiContext context, IAudioDevices devices)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _devices = devices;
        // This constructor starts the timer: stop it, or empty outputs would be stored before they are read.
        _saveTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(500), DispatcherPriority.Background, async (_, _) => await SaveAsync().ConfigureAwait(true));
        _saveTimer.Stop();
        AddOscCommand = new RelayCommand(preset => { AddOsc(preset as string); return Task.CompletedTask; });
        AddMidiCommand = new RelayCommand(() => { AddMidi(); return Task.CompletedTask; });
        RemoveCommand = new RelayCommand(row => { Remove(row as TargetRow); return Task.CompletedTask; });
        TestCommand = new RelayCommand(TestAsync);
        CreateSignalLog();
    }

    /// <summary>Gets the OSC receivers.</summary>
    public ObservableCollection<OscTargetRow> Osc { get; } = [];

    /// <summary>Gets the MIDI receivers.</summary>
    public ObservableCollection<MidiTargetRow> Midi { get; } = [];

    /// <summary>Gets the MIDI ports of this computer.</summary>
    public IReadOnlyList<string> MidiPorts { get; private set; } = [];

    /// <summary>Gets whether this computer has MIDI ports (macOS lists none for now).</summary>
    public bool HasMidiPorts => MidiPorts.Count > 0;

    /// <summary>Gets the sound outputs to send timecode on.</summary>
    public IReadOnlyList<string> Devices { get; private set; } = [];

    /// <summary>Gets the command that adds an OSC receiver; the parameter is a preset ("qlab", "companion") or nothing.</summary>
    public RelayCommand AddOscCommand { get; }

    /// <summary>Gets the command that adds a MIDI receiver.</summary>
    public RelayCommand AddMidiCommand { get; }

    /// <summary>Gets the command that removes a receiver.</summary>
    public RelayCommand RemoveCommand { get; }

    /// <summary>Gets the command that sends a test to a receiver.</summary>
    public RelayCommand TestCommand { get; }

    /// <summary>Gets or sets whether timecode is sent.</summary>
    public bool LtcEnabled
    {
        get => _ltcEnabled;
        set => Change(ref _ltcEnabled, value);
    }

    /// <summary>Gets or sets the sound output timecode is sent on.</summary>
    public string? LtcDevice
    {
        get => _ltcDevice;
        set => Change(ref _ltcDevice, value);
    }

    /// <summary>Gets or sets the frame rate as a list position: 24, 25 or 30.</summary>
    public int LtcFpsIndex
    {
        get => _ltcFpsIndex;
        set => Change(ref _ltcFpsIndex, Math.Clamp(value, 0, FrameRates.Length - 1));
    }

    /// <summary>Gets or sets whether each entry gets its own hour.</summary>
    public bool LtcHourPerEntry
    {
        get => _ltcHourPerEntry;
        set => Change(ref _ltcHourPerEntry, value);
    }

    /// <summary>Gets or sets the timecode level, from 0.05 to 1.</summary>
    public double LtcLevel
    {
        get => _ltcLevel;
        set => Change(ref _ltcLevel, Math.Clamp(value, 0.05, 1));
    }

    /// <summary>Reads the outputs, the MIDI ports and the sound outputs.</summary>
    /// <returns>A task that completes when shown.</returns>
    public async Task LoadAsync()
    {
        var outputs = await _context.Query(new GetShowOutputs()).ConfigureAwait(true);
        MidiPorts = await _context.Query(new GetMidiPorts()).ConfigureAwait(true);
        Devices = _devices.GetPlaybackDevices();
        _loading = true;
        Osc.Clear();
        Midi.Clear();
        foreach (var target in outputs.Osc)
        {
            Osc.Add(new OscTargetRow(target, Changed));
        }

        foreach (var target in outputs.Midi)
        {
            Midi.Add(new MidiTargetRow(target, MidiPorts, Changed));
        }

        LtcEnabled = outputs.Ltc.Enabled;
        LtcDevice = outputs.Ltc.Device;
        LtcFpsIndex = Array.IndexOf(FrameRates, outputs.Ltc.Fps) is var i and >= 0 ? i : 1;
        LtcHourPerEntry = outputs.Ltc.HourPerEntry;
        LtcLevel = outputs.Ltc.Level;
        _loading = false;
        foreach (var name in new[] { nameof(MidiPorts), nameof(HasMidiPorts), nameof(Devices) })
        {
            OnPropertyChanged(name);
        }

        RaiseSummaries();
    }

    /// <summary>Stores a change still waiting and stops the signal log, when the window closes.</summary>
    /// <returns>A task that completes when stored.</returns>
    public async Task CloseAsync()
    {
        StopSignalLog();
        if (_saveTimer.IsEnabled)
        {
            await SaveAsync().ConfigureAwait(true);
        }
    }

    private void AddOsc(string? preset)
    {
        var target = preset switch
        {
            // QLab listens on 53000 and starts a cue by its number; Companion listens on 12321.
            "qlab" => OscTarget.New("QLab") with { Port = 53000, CueAddress = "/cue/{value}/start" },
            "companion" => OscTarget.New("Companion") with { Port = 12321 },
            _ => OscTarget.New(Localizer.Get("Outputs_NewOsc")),
        };
        Osc.Add(new OscTargetRow(target, Changed));
        Changed();
    }

    private void AddMidi()
    {
        Midi.Add(new MidiTargetRow(MidiTarget.New(Localizer.Get("Outputs_NewMidi"), MidiPorts.Count > 0 ? MidiPorts[0] : string.Empty), MidiPorts, Changed));
        Changed();
    }

    private void Remove(TargetRow? row)
    {
        var removed = row switch
        {
            OscTargetRow osc => Osc.Remove(osc),
            MidiTargetRow midi => Midi.Remove(midi),
            _ => false,
        };
        if (removed)
        {
            Changed();
        }
    }

    private async Task TestAsync(object? parameter)
    {
        if (parameter is TargetRow row)
        {
            await SaveAsync().ConfigureAwait(true);   // the test goes to the address as it is now
            await _context.RunAsync(() => _context.Send(new TestShowOutput(row.Id))).ConfigureAwait(true);
        }
    }

    private void Change<T>(ref T field, T value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (SetProperty(ref field, value, name))
        {
            Changed();
        }
    }

    private void Changed()
    {
        if (_loading)
        {
            return;
        }

        RaiseSummaries();
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    private async Task SaveAsync()
    {
        _saveTimer.Stop();
        var outputs = new ShowOutputs(
            [.. Osc.Select(r => r.ToTarget())],
            [.. Midi.Select(r => r.ToTarget())],
            new LtcSettings(LtcEnabled, LtcDevice, FrameRates[LtcFpsIndex], LtcHourPerEntry, LtcLevel));
        await _context.RunAsync(() => _context.Send(new SetShowOutputs(outputs))).ConfigureAwait(true);
    }
}

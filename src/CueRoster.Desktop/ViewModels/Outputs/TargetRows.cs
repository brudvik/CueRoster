using CueRoster.Application.Outputs;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain.Teams;

namespace CueRoster.Desktop.ViewModels.Outputs;

/// <summary>A cue point kind a receiver can take, as a check box.</summary>
public sealed class KindChoice : ViewModelBase
{
    private readonly Action _changed;
    private bool _isChecked;

    /// <summary>Creates the choice.</summary>
    /// <param name="kind">The kind.</param>
    /// <param name="isChecked">Whether the receiver takes it.</param>
    /// <param name="changed">Called after it is ticked or cleared.</param>
    public KindChoice(CueKind kind, bool isChecked, Action changed)
    {
        Kind = kind;
        _isChecked = isChecked;
        _changed = changed;
    }

    /// <summary>Gets the kind.</summary>
    public CueKind Kind { get; }

    /// <summary>Gets its name, such as "Light".</summary>
    public string Label => Localizer.Get("CueKind_" + Kind);

    /// <summary>Gets or sets whether the receiver takes it.</summary>
    public bool IsChecked
    {
        get => _isChecked;
        set
        {
            if (SetProperty(ref _isChecked, value))
            {
                _changed();
            }
        }
    }
}

/// <summary>What OSC and MIDI receivers have in common, as edited in the outputs window.</summary>
public abstract class TargetRow : ViewModelBase
{
    private string _name;
    private bool _enabled;
    private bool _allSignals;

    /// <summary>Creates the row.</summary>
    /// <param name="target">The receiver as stored.</param>
    /// <param name="name">Its name.</param>
    /// <param name="changed">Called after any change.</param>
    protected TargetRow(IOutputTarget target, string name, Action changed)
    {
        ArgumentNullException.ThrowIfNull(target);
        Id = target.Id;
        _name = name;
        _enabled = target.Enabled;
        _allSignals = target.AllSignals;
        Changed = changed;

        // No kinds ticked means every kind, shown as all ticked.
        Kinds = [.. Enum.GetValues<CueKind>().Select(k => new KindChoice(k, target.Kinds.Count == 0 || target.Kinds.Contains(k), changed))];
    }

    /// <summary>Gets the receiver's identity.</summary>
    public Guid Id { get; }

    /// <summary>Gets the cue point kinds, as check boxes.</summary>
    public IReadOnlyList<KindChoice> Kinds { get; }

    /// <summary>Gets or sets its name.</summary>
    public string Name
    {
        get => _name;
        set => Change(ref _name, value ?? string.Empty);
    }

    /// <summary>Gets or sets whether it receives signals.</summary>
    public bool Enabled
    {
        get => _enabled;
        set => Change(ref _enabled, value);
    }

    /// <summary>Gets or sets whether it receives the show's moments as well as cue points.</summary>
    public bool AllSignals
    {
        get => _allSignals;
        set => Change(ref _allSignals, value);
    }

    /// <summary>Gets what to call after a change.</summary>
    protected Action Changed { get; }

    /// <summary>The kinds ticked; empty when all are (every kind, also kinds added later).</summary>
    protected IReadOnlyList<CueKind> TickedKinds() =>
        Kinds.All(k => k.IsChecked) ? [] : [.. Kinds.Where(k => k.IsChecked).Select(k => k.Kind)];

    /// <summary>Sets a field and reports the change.</summary>
    /// <typeparam name="T">The field's type.</typeparam>
    /// <param name="field">The field.</param>
    /// <param name="value">The new value.</param>
    /// <param name="name">The property's name.</param>
    protected void Change<T>(ref T field, T value, [System.Runtime.CompilerServices.CallerMemberName] string? name = null)
    {
        if (SetProperty(ref field, value, name))
        {
            Changed();
        }
    }
}

/// <summary>An OSC receiver, as edited in the outputs window.</summary>
public sealed class OscTargetRow : TargetRow
{
    private string _host;
    private decimal _port;
    private string _prefix;
    private string _cueAddress;

    /// <summary>Creates the row.</summary>
    /// <param name="target">The receiver as stored.</param>
    /// <param name="changed">Called after any change.</param>
    public OscTargetRow(OscTarget target, Action changed)
        : base(target, target?.Name ?? string.Empty, changed)
    {
        _host = target!.Host;
        _port = target.Port;
        _prefix = target.Prefix;
        _cueAddress = target.CueAddress ?? string.Empty;
    }

    /// <summary>Gets or sets the receiver's IP address or name.</summary>
    public string Host
    {
        get => _host;
        set => Change(ref _host, value ?? string.Empty);
    }

    /// <summary>Gets or sets its UDP port.</summary>
    public decimal Port
    {
        get => _port;
        set => Change(ref _port, value);
    }

    /// <summary>Gets or sets the start of every address, such as "/hall-a".</summary>
    public string Prefix
    {
        get => _prefix;
        set => Change(ref _prefix, value ?? string.Empty);
    }

    /// <summary>Gets or sets the receiver's own cue address, such as "/cue/{value}/start".</summary>
    public string CueAddress
    {
        get => _cueAddress;
        set => Change(ref _cueAddress, value ?? string.Empty);
    }

    /// <summary>The receiver as the row describes it.</summary>
    /// <returns>The receiver.</returns>
    public OscTarget ToTarget() =>
        new(Id, Name, Enabled, Host, (int)Port, Prefix, AllSignals, TickedKinds(), string.IsNullOrWhiteSpace(CueAddress) ? null : CueAddress);
}

/// <summary>A MIDI receiver, as edited in the outputs window.</summary>
public sealed class MidiTargetRow : TargetRow
{
    private string _port;
    private int _modeIndex;
    private decimal _channel;
    private decimal _baseNote;
    private decimal _deviceId;
    private string _cueList;

    /// <summary>Creates the row.</summary>
    /// <param name="target">The receiver as stored.</param>
    /// <param name="ports">The MIDI ports of this computer.</param>
    /// <param name="changed">Called after any change.</param>
    public MidiTargetRow(MidiTarget target, IReadOnlyList<string> ports, Action changed)
        : base(target, target?.Name ?? string.Empty, changed)
    {
        _port = target!.Port;
        _modeIndex = (int)target.Mode;
        _channel = target.Channel;
        _baseNote = target.BaseNote;
        _deviceId = target.DeviceId;
        _cueList = target.CueList ?? string.Empty;

        // A port that is unplugged now stays in the list, so the choice is kept.
        Ports = ports.Contains(_port) || _port.Length == 0 ? ports : [.. ports, _port];
    }

    /// <summary>Gets the MIDI ports to choose from.</summary>
    public IReadOnlyList<string> Ports { get; }

    /// <summary>Gets or sets the MIDI port.</summary>
    public string Port
    {
        get => _port;
        set => Change(ref _port, value ?? string.Empty);
    }

    /// <summary>Gets or sets the mode as a list position: 0 notes, 1 MIDI Show Control.</summary>
    public int ModeIndex
    {
        get => _modeIndex;
        set
        {
            Change(ref _modeIndex, Math.Clamp(value, 0, 1));
            OnPropertyChanged(nameof(IsShowControl));
            OnPropertyChanged(nameof(IsNotes));
        }
    }

    /// <summary>Gets whether it speaks MIDI Show Control.</summary>
    public bool IsShowControl => _modeIndex == (int)MidiMode.ShowControl;

    /// <summary>Gets whether it takes notes.</summary>
    public bool IsNotes => !IsShowControl;

    /// <summary>Gets or sets the MIDI channel, 1–16.</summary>
    public decimal Channel
    {
        get => _channel;
        set => Change(ref _channel, value);
    }

    /// <summary>Gets or sets the first note used for the show's moments.</summary>
    public decimal BaseNote
    {
        get => _baseNote;
        set => Change(ref _baseNote, value);
    }

    /// <summary>Gets or sets the MSC device id (127 for all).</summary>
    public decimal DeviceId
    {
        get => _deviceId;
        set => Change(ref _deviceId, value);
    }

    /// <summary>Gets or sets the MSC cue list, if the desk needs one.</summary>
    public string CueList
    {
        get => _cueList;
        set => Change(ref _cueList, value ?? string.Empty);
    }

    /// <summary>The receiver as the row describes it.</summary>
    /// <returns>The receiver.</returns>
    public MidiTarget ToTarget() => new(
        Id, Name, Enabled, Port, (MidiMode)ModeIndex, (int)Channel, (int)BaseNote, (int)DeviceId,
        string.IsNullOrWhiteSpace(CueList) ? null : CueList, AllSignals, TickedKinds());
}

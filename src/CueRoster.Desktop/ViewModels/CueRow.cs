using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;
using CueRoster.Domain.Teams;

namespace CueRoster.Desktop.ViewModels;

/// <summary>A cue point, as listed on the Sequence page: its name, kind and value can be edited.</summary>
public sealed class CueRow : ViewModelBase
{
    private readonly Action _changed;
    private string _name;
    private CueKind _kind;
    private string _value;

    /// <summary>Creates the row.</summary>
    /// <param name="cue">The cue point as stored.</param>
    /// <param name="trackTitle">The track's number and title.</param>
    /// <param name="fromGo">The time from GO, for the list.</param>
    /// <param name="changed">Called after the operator changes it.</param>
    public CueRow(CuePoint cue, string trackTitle, TimeSpan fromGo, Action changed)
    {
        ArgumentNullException.ThrowIfNull(cue);
        Id = cue.Id;
        Track = cue.Track;
        At = cue.At;
        TrackTitle = trackTitle;
        FromGo = fromGo;
        _name = cue.Name;
        _kind = cue.Kind;
        _value = cue.Value ?? string.Empty;
        _changed = changed;
    }

    /// <summary>Gets the cue point's identity.</summary>
    public Guid Id { get; }

    /// <summary>Gets its track.</summary>
    public TrackId Track { get; }

    /// <summary>Gets the track's number and title.</summary>
    public string TrackTitle { get; }

    /// <summary>Gets the position in the file.</summary>
    public TimeSpan At { get; }

    /// <summary>Gets the time from GO.</summary>
    public TimeSpan FromGo { get; }

    /// <summary>Gets the time from GO as text, such as "1:23,4".</summary>
    public string TimeText => SequenceViewModel.FormatTime(FromGo.TotalSeconds);

    /// <summary>Gets or sets the name (what happens), such as "Lights blue".</summary>
    public string Name
    {
        get => _name;
        set => Change(ref _name, value);
    }

    /// <summary>Gets or sets the kind as a list position, in the order of <see cref="CueKind"/>.</summary>
    public int KindIndex
    {
        get => (int)_kind;
        set
        {
            if (Enum.IsDefined((CueKind)value) && SetProperty(ref _kind, (CueKind)value))
            {
                OnPropertyChanged(nameof(ValueHint));
                _changed();
            }
        }
    }

    /// <summary>Gets or sets the value: a desk's cue number, a MIDI note or a text for the hall screen.</summary>
    public string Value
    {
        get => _value;
        set => Change(ref _value, value);
    }

    /// <summary>Gets what the value field is for, given the kind.</summary>
    public string ValueHint => Localization.Localizer.Get(_kind == CueKind.Text ? "Sequence_ValueText" : "Sequence_ValueNumber");

    /// <summary>Gets the track it is in, such as "2. Routine".</summary>
    public string Detail => TrackTitle;

    /// <summary>The cue point as the row describes it.</summary>
    /// <returns>The cue point.</returns>
    public CuePoint ToCuePoint() =>
        new(Id, Track, At, string.IsNullOrWhiteSpace(_name) ? "Cue" : _name, _kind, string.IsNullOrWhiteSpace(_value) ? null : _value.Trim());

    private void Change(ref string field, string value)
    {
        if (SetProperty(ref field, value ?? string.Empty))
        {
            _changed();
        }
    }
}

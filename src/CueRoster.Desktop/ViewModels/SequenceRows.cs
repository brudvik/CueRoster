using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;

namespace CueRoster.Desktop.ViewModels;

/// <summary>The transition into one track of a sequence, as edited on the Sequence page.</summary>
public sealed class TransitionRow : ViewModelBase
{
    private readonly Action _changed;
    private bool _isCrossfade;
    private decimal _seconds;

    /// <summary>Creates the row.</summary>
    /// <param name="track">The track the transition leads into.</param>
    /// <param name="title">Its number and title, such as "2. Routine".</param>
    /// <param name="isCrossfade">Whether the tracks overlap.</param>
    /// <param name="seconds">The pause, or the overlap.</param>
    /// <param name="changed">Called after the operator changes it.</param>
    public TransitionRow(TrackId track, string title, bool isCrossfade, decimal seconds, Action changed)
    {
        Track = track;
        Title = title;
        _isCrossfade = isCrossfade;
        _seconds = seconds;
        _changed = changed;
    }

    /// <summary>Gets the track the transition leads into.</summary>
    public TrackId Track { get; }

    /// <summary>Gets the track's number and title.</summary>
    public string Title { get; }

    /// <summary>Gets or sets whether the tracks overlap (a crossfade) rather than pause.</summary>
    public bool IsCrossfade
    {
        get => _isCrossfade;
        set
        {
            if (SetProperty(ref _isCrossfade, value))
            {
                OnPropertyChanged(nameof(IsPause));
                OnPropertyChanged(nameof(MaxSeconds));
                Seconds = Math.Min(Seconds, MaxSeconds);
                _changed();
            }
        }
    }

    /// <summary>Gets or sets whether the next track waits (a pause) rather than overlap.</summary>
    public bool IsPause
    {
        get => !_isCrossfade;
        set => IsCrossfade = !value;
    }

    /// <summary>Gets or sets the kind as a list position: 0 a pause, 1 a crossfade.</summary>
    public int KindIndex
    {
        get => _isCrossfade ? 1 : 0;
        set
        {
            IsCrossfade = value == 1;
            OnPropertyChanged();
        }
    }

    /// <summary>Gets the longest pause or crossfade allowed.</summary>
    public decimal MaxSeconds => (decimal)(_isCrossfade ? Domain.Teams.EntrySequence.MaxCrossfade : Domain.Teams.EntrySequence.MaxWait).TotalSeconds;

    /// <summary>Gets or sets the pause or overlap in seconds; zero follows straight on.</summary>
    public decimal Seconds
    {
        get => _seconds;
        set
        {
            if (SetProperty(ref _seconds, Math.Clamp(value, 0, MaxSeconds)))
            {
                _changed();
            }
        }
    }
}

/// <summary>A cue point, as listed on the Sequence page.</summary>
public sealed class CueRow : ViewModelBase
{
    private readonly Action _changed;
    private string _name;

    /// <summary>Creates the row.</summary>
    /// <param name="id">The cue point.</param>
    /// <param name="track">Its track.</param>
    /// <param name="trackTitle">The track's number and title.</param>
    /// <param name="at">The position in the file.</param>
    /// <param name="fromGo">The time from GO, for the list.</param>
    /// <param name="name">Its name.</param>
    /// <param name="changed">Called after the operator renames it.</param>
    public CueRow(Guid id, TrackId track, string trackTitle, TimeSpan at, TimeSpan fromGo, string name, Action changed)
    {
        Id = id;
        Track = track;
        TrackTitle = trackTitle;
        At = at;
        FromGo = fromGo;
        _name = name;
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

    /// <summary>Gets the time from GO as text, such as "1:23.4".</summary>
    public string TimeText => Format(FromGo);

    /// <summary>Gets or sets the name (what happens), such as "Lights blue".</summary>
    public string Name
    {
        get => _name;
        set
        {
            if (SetProperty(ref _name, value))
            {
                _changed();
            }
        }
    }

    /// <summary>Gets the track it is in, such as "2. Routine".</summary>
    public string Detail => TrackTitle;

    private static string Format(TimeSpan time) => SequenceViewModel.FormatTime(time.TotalSeconds);
}

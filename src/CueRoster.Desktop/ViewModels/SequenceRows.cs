using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;

namespace CueRoster.Desktop.ViewModels;

/// <summary>The transition into one track of a sequence, as edited on the Sequence page.</summary>
public sealed class TransitionRow : ViewModelBase
{
    /// <summary>The list position of a pause.</summary>
    public const int PauseKind = 0;

    /// <summary>The list position of a crossfade.</summary>
    public const int CrossfadeKind = 1;

    /// <summary>The list position of a stop that waits for GO.</summary>
    public const int HoldKind = 2;

    private readonly Action _changed;
    private int _kind;
    private decimal _seconds;

    /// <summary>Creates the row.</summary>
    /// <param name="track">The track the transition leads into.</param>
    /// <param name="title">Its number and title, such as "2. Routine".</param>
    /// <param name="transition">The transition as stored.</param>
    /// <param name="changed">Called after the operator changes it.</param>
    public TransitionRow(TrackId track, string title, Domain.Teams.TrackTransition transition, Action changed)
    {
        ArgumentNullException.ThrowIfNull(transition);
        Track = track;
        Title = title;
        _kind = transition.Hold ? HoldKind : transition.Crossfade ? CrossfadeKind : PauseKind;
        _seconds = (decimal)transition.Duration.TotalSeconds;
        _changed = changed;
    }

    /// <summary>Gets the track the transition leads into.</summary>
    public TrackId Track { get; }

    /// <summary>Gets the track's number and title.</summary>
    public string Title { get; }

    /// <summary>Gets or sets the kind as a list position: pause, crossfade or stop.</summary>
    public int KindIndex
    {
        get => _kind;
        set
        {
            if (SetProperty(ref _kind, Math.Clamp(value, PauseKind, HoldKind)))
            {
                OnPropertyChanged(nameof(HasSeconds));
                OnPropertyChanged(nameof(MaxSeconds));
                _seconds = Math.Min(_seconds, MaxSeconds);
                OnPropertyChanged(nameof(Seconds));
                _changed();
            }
        }
    }

    /// <summary>Gets whether the tracks overlap.</summary>
    public bool IsCrossfade => _kind == CrossfadeKind;

    /// <summary>Gets whether the sequence stops and waits for GO.</summary>
    public bool IsHold => _kind == HoldKind;

    /// <summary>Gets whether a time applies (a stop waits for GO however long it takes).</summary>
    public bool HasSeconds => !IsHold;

    /// <summary>Gets the longest pause or crossfade allowed.</summary>
    public decimal MaxSeconds => (decimal)(IsCrossfade ? Domain.Teams.EntrySequence.MaxCrossfade : Domain.Teams.EntrySequence.MaxWait).TotalSeconds;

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

    /// <summary>Gets whether the row says anything a straight follow-on does not.</summary>
    public bool IsSet => IsHold || _seconds > 0;

    /// <summary>The transition as the row describes it.</summary>
    /// <returns>The transition.</returns>
    public Domain.Teams.TrackTransition ToTransition() =>
        new(Track, IsHold ? TimeSpan.Zero : TimeSpan.FromSeconds((double)_seconds), IsCrossfade, IsHold);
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

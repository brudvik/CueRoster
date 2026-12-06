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

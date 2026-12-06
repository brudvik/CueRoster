using System.Globalization;
using CueRoster.Application.Queries;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;

namespace CueRoster.Desktop.ViewModels;

/// <summary>One line of the program page: an entry with its tracks, or a break.</summary>
public sealed class ProgramLineViewModel : ViewModelBase
{
    private bool _isNext;
    private bool _isCurrent;
    private int _nextTrack = -1;
    private string _clockText = string.Empty;
    private string _expectedText = string.Empty;

    /// <summary>Creates the line from the run-order query.</summary>
    /// <param name="line">The line.</param>
    /// <param name="number">The entry's number in the program (breaks are not numbered).</param>
    /// <param name="playTrack">Plays one of the entry's tracks by hand.</param>
    public ProgramLineViewModel(RunOrderLine line, int? number, Func<EntryId, TrackId, Task> playTrack)
    {
        ArgumentNullException.ThrowIfNull(line);
        Item = line.Item;
        Number = number?.ToString(CultureInfo.CurrentCulture) ?? string.Empty;
        if (line.Entry is { } entry)
        {
            Entry = entry.Entry;
            Title = entry.TeamName;
            Subtitle = entry.Category is { Length: > 0 } category ? $"{entry.Title} · {category}" : entry.Title;
            DurationText = TimeText.Format(entry.TotalDuration);
            MaxText = entry.MaxDuration is { } max ? Localizer.Format("Program_Max", TimeText.Format(max)) : string.Empty;
            OverText = entry.Overrun is { } over ? Localizer.Format("Program_Over", TimeText.Format(over)) : string.Empty;
            Tracks = entry.Tracks
                .Select((t, i) => new TrackLineViewModel(i, t.Title, TimeText.Format(t.Duration), () => playTrack(entry.Entry, t.Track)))
                .ToList();
            HasNoMusic = entry.Tracks.Count == 0;
            HasSequence = entry.Sequence is not null;
        }
        else
        {
            IsBreak = true;
            Title = line.BreakLabel ?? string.Empty;
            Subtitle = line.BreakDuration is { } length
                ? $"{Localizer.Get("Program_Break")} · {Localizer.Format("Program_Minutes", (int)Math.Round(length.TotalMinutes))}"
                : Localizer.Get("Program_Break");
            BreakDuration = line.BreakDuration;
            DurationText = MaxText = OverText = string.Empty;
            Tracks = [];
        }
    }

    /// <summary>Gets the program line.</summary>
    public ProgramItemId Item { get; }

    /// <summary>Gets the entry, or <see langword="null"/> for a break.</summary>
    public EntryId? Entry { get; }

    /// <summary>Gets the number shown in front of the line.</summary>
    public string Number { get; }

    /// <summary>Gets whether the entry runs as a sequence (its tracks follow on their own after one GO).</summary>
    public bool HasSequence { get; }

    /// <summary>Gets whether this is a break.</summary>
    public bool IsBreak { get; }

    /// <summary>Gets how long a break lasts, if given.</summary>
    public TimeSpan? BreakDuration { get; }

    /// <summary>Gets the planned start, such as "10:04"; empty when times are not planned.</summary>
    public string ClockText
    {
        get => _clockText;
        private set => SetProperty(ref _clockText, value);
    }

    /// <summary>Gets the start expected now, such as "≈ 10:12", when it differs from the plan; otherwise empty.</summary>
    public string ExpectedText
    {
        get => _expectedText;
        private set => SetProperty(ref _expectedText, value);
    }

    /// <summary>Shows the line's planned and expected start.</summary>
    /// <param name="times">The times, or <see langword="null"/> when none are planned.</param>
    public void ShowTimes(ScheduledLine? times)
    {
        ClockText = times?.Planned is { } planned ? TimeText.FormatClock(planned) : string.Empty;
        ExpectedText = times is { Planned: { } p, Expected: { } e } && Math.Abs((e - p).TotalMinutes) >= 1
            ? $"≈ {TimeText.FormatClock(e)}"
            : string.Empty;
    }

    /// <summary>Gets whether this entry has no music yet.</summary>
    public bool HasNoMusic { get; }

    /// <summary>Gets the team name, or the break's label.</summary>
    public string Title { get; }

    /// <summary>Gets the entry title and category, or "Break".</summary>
    public string Subtitle { get; }

    /// <summary>Gets the entry's total playing time.</summary>
    public string DurationText { get; }

    /// <summary>Gets the maximum time, such as "max 4:30".</summary>
    public string MaxText { get; }

    /// <summary>Gets how much the music is over the maximum, or empty.</summary>
    public string OverText { get; }

    /// <summary>Gets whether the music is longer than the maximum time.</summary>
    public bool IsOver => OverText.Length > 0;

    /// <summary>Gets the tracks.</summary>
    public IReadOnlyList<TrackLineViewModel> Tracks { get; }

    /// <summary>Gets or sets whether GO starts this line next.</summary>
    public bool IsNext
    {
        get => _isNext;
        set
        {
            if (SetProperty(ref _isNext, value))
            {
                OnPropertyChanged(nameof(ShowNextBadge));
            }
        }
    }

    /// <summary>Gets or sets whether this line was last started by GO.</summary>
    public bool IsCurrent
    {
        get => _isCurrent;
        set
        {
            if (SetProperty(ref _isCurrent, value))
            {
                OnPropertyChanged(nameof(ShowNextBadge));
            }
        }
    }

    /// <summary>
    /// Gets whether to show the "next" badge: not while the line itself is on
    /// the floor (its next track is then shown in bold instead).
    /// </summary>
    public bool ShowNextBadge => _isNext && !_isCurrent;

    /// <summary>Marks which track GO starts next (-1 for none).</summary>
    /// <param name="index">The track's index in this entry.</param>
    public void SetNextTrack(int index)
    {
        if (_nextTrack == index)
        {
            return;
        }

        _nextTrack = index;
        foreach (var track in Tracks)
        {
            track.IsNext = track.Index == index;
        }
    }
}

/// <summary>A track under an entry on the program page, with a button to play it by hand.</summary>
public sealed class TrackLineViewModel : ViewModelBase
{
    private bool _isNext;

    /// <summary>Creates the track line.</summary>
    /// <param name="index">The track's index in the entry.</param>
    /// <param name="title">The track title.</param>
    /// <param name="durationText">The playing time.</param>
    /// <param name="play">Plays the track by hand.</param>
    public TrackLineViewModel(int index, string title, string durationText, Func<Task> play)
    {
        Index = index;
        Title = title;
        DurationText = durationText;
        PlayCommand = new RelayCommand(play);
    }

    /// <summary>Gets the track's index in the entry.</summary>
    public int Index { get; }

    /// <summary>Gets the track title.</summary>
    public string Title { get; }

    /// <summary>Gets the playing time.</summary>
    public string DurationText { get; }

    /// <summary>Gets the command that plays this track by hand.</summary>
    public RelayCommand PlayCommand { get; }

    /// <summary>Gets or sets whether GO starts this track next.</summary>
    public bool IsNext
    {
        get => _isNext;
        set => SetProperty(ref _isNext, value);
    }
}

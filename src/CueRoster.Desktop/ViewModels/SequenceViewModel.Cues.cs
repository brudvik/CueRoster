using System.Collections.ObjectModel;
using Avalonia.Threading;
using CueRoster.Application.Playback;
using CueRoster.Desktop.Controls;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain.Teams;

namespace CueRoster.Desktop.ViewModels;

// Cue points (added by double-clicking the timeline, dragged, renamed) and
// listening on the headphones from the play position.
public sealed partial class SequenceViewModel
{
    private readonly DispatcherTimer _previewTimer;
    private CueRow? _selectedCue;
    private double? _playhead;
    private (int Track, double From)? _previewing;

    /// <summary>Gets the cue points, in time order.</summary>
    public ObservableCollection<CueRow> Cues { get; } = [];

    /// <summary>Gets whether there are cue points.</summary>
    public bool HasCues => Cues.Count > 0;

    /// <summary>Gets or sets the cue point selected in the list (highlighted on the timeline).</summary>
    public CueRow? SelectedCue
    {
        get => _selectedCue;
        set
        {
            if (SetProperty(ref _selectedCue, value))
            {
                UpdateLayout();
            }
        }
    }

    /// <summary>Gets or sets the play position, in seconds from GO.</summary>
    public double? Playhead
    {
        get => _playhead;
        set
        {
            if (SetProperty(ref _playhead, value))
            {
                OnPropertyChanged(nameof(PlayheadText));
                RaiseBeats();
            }
        }
    }

    /// <summary>Gets the play position as text, such as "1:02.5".</summary>
    public string PlayheadText => FormatTime(_playhead ?? 0);

    /// <summary>Formats seconds as minutes, seconds and tenths, such as "2:48,1" (in the UI's language).</summary>
    /// <param name="seconds">The time.</param>
    /// <returns>The text.</returns>
    public static string FormatTime(double seconds)
    {
        var tenths = (long)Math.Round(Math.Max(0, seconds) * 10);
        return string.Format(Localizer.Culture, "{0}:{1:00.0}", tenths / 600, tenths % 600 / 10.0);
    }

    /// <summary>Gets whether a preview plays.</summary>
    public bool IsPreviewing => _previewing is not null;

    /// <summary>Gets the command that moves the play position (seconds from GO).</summary>
    public RelayCommand PickCommand { get; private set; } = null!;

    /// <summary>Gets the command that adds a cue point at a time (seconds from GO).</summary>
    public RelayCommand AddCueCommand { get; private set; } = null!;

    /// <summary>Gets the command that adds a cue point at the play position.</summary>
    public RelayCommand AddCueHereCommand { get; private set; } = null!;

    /// <summary>Gets the command that selects a cue point by identity.</summary>
    public RelayCommand SelectCueCommand { get; private set; } = null!;

    /// <summary>Gets the command that moves a cue point (<see cref="CueMove"/>).</summary>
    public RelayCommand MoveCueCommand { get; private set; } = null!;

    /// <summary>Gets the command that removes a cue point (the row).</summary>
    public RelayCommand RemoveCueCommand { get; private set; } = null!;

    /// <summary>Gets the command that plays from the play position on the headphones.</summary>
    public RelayCommand PreviewCommand { get; private set; } = null!;

    /// <summary>Gets the command that stops the preview.</summary>
    public RelayCommand StopPreviewCommand { get; private set; } = null!;

    private void InitializeCueCommands()
    {
        PickCommand = new RelayCommand(p => Pick(p is double s ? s : 0));
        // Cue points are an advanced feature: a double-click on the timeline
        // adds one only while advanced features are shown.
        AddCueCommand = new RelayCommand(p => AddCue(p is double s ? s : 0), () => Mode.ShowAdvanced);
        AddCueHereCommand = new RelayCommand(() => AddCue(Playhead ?? 0), () => HasEntry);
        SelectCueCommand = new RelayCommand(p =>
        {
            SelectedCue = Cues.FirstOrDefault(c => p is Guid id && c.Id == id);
            return Task.CompletedTask;
        });
        MoveCueCommand = new RelayCommand(p => p is CueMove move ? MoveCue(move) : Task.CompletedTask);
        RemoveCueCommand = new RelayCommand(p =>
        {
            if (p is CueRow row && Cues.Remove(row))
            {
                SelectedCue = null;
                CuesChanged();
            }

            return Task.CompletedTask;
        });
        PreviewCommand = new RelayCommand(() => Context.RunAsync(PreviewAsync), () => HasEntry);
        StopPreviewCommand = new RelayCommand(StopPreviewAsync);
    }

    private void FillCues(EntrySequence sequence)
    {
        Cues.Clear();
        var tracks = _entry?.Tracks ?? [];
        var layout = _entry is null ? SequenceLayout.Empty : SequenceLayout.Build(_entry, sequence, _peaks, null);
        foreach (var cue in sequence.CuePoints)
        {
            var index = tracks.ToList().FindIndex(t => t.Track == cue.Track);
            if (index >= 0)
            {
                var fromGo = TimeSpan.FromSeconds(layout.TrackStart(index)) + (cue.At - tracks[index].Start);
                Cues.Add(new CueRow(cue, $"{index + 1}. {tracks[index].Title}", fromGo, Changed));
            }
        }

        var sorted = Cues.OrderBy(c => c.FromGo).ToList();
        Cues.Clear();
        sorted.ForEach(Cues.Add);
        OnPropertyChanged(nameof(HasCues));
    }

    private Task Pick(double seconds)
    {
        if (IsRehearsing)
        {
            JumpRehearsal(seconds);
            return Task.CompletedTask;
        }

        Playhead = seconds;
        return IsPreviewing ? Context.RunAsync(PreviewAsync) : Task.CompletedTask;
    }

    private Task AddCue(double seconds)
    {
        if (Place(Guid.NewGuid(), Snapped(seconds), Localizer.Format("Sequence_CueName", Cues.Count + 1)) is { } row)
        {
            Cues.Add(row);
            SelectedCue = row;
            CuesChanged();
        }

        return Task.CompletedTask;
    }

    private Task MoveCue(CueMove move)
    {
        var old = Cues.FirstOrDefault(c => c.Id == move.Id);
        if (old is not null && Place(old.Id, Snapped(move.At), old.Name, (CueKind)old.KindIndex, old.Value) is { } row)
        {
            Cues[Cues.IndexOf(old)] = row;
            SelectedCue = row;
            CuesChanged();
        }
        else
        {
            UpdateLayout();   // dropped in a pause: back where it was
        }

        return Task.CompletedTask;
    }

    /// <summary>A cue point at a time on the timeline; <see langword="null"/> in a wait or pause.</summary>
    private CueRow? Place(Guid id, double seconds, string name, CueKind kind = CueKind.General, string? value = null)
    {
        if (_entry is null || Layout.Locate(seconds) is not { } spot)
        {
            return null;
        }

        var track = _entry.Tracks[spot.TrackIndex];
        var at = TimeSpan.FromSeconds(Math.Round(spot.FileFraction * track.FileLength.TotalSeconds, 1));
        return new CueRow(new CuePoint(id, track.Track, at, name, kind, value), $"{spot.TrackIndex + 1}. {track.Title}", TimeSpan.FromSeconds(seconds), Changed);
    }

    private void CuesChanged()
    {
        var sorted = Cues.OrderBy(c => c.FromGo).ToList();
        if (!sorted.SequenceEqual(Cues))
        {
            Cues.Clear();
            sorted.ForEach(Cues.Add);
        }

        OnPropertyChanged(nameof(HasCues));
        Changed();
    }

    /// <summary>Plays the track at the play position on the headphones, from there to the track's end.</summary>
    private async Task PreviewAsync()
    {
        if (_entry is null || _entryId is not { } entry)
        {
            return;
        }

        await StopRehearsalAsync().ConfigureAwait(true);

        // In a wait or pause, the next track plays from its start.
        var at = Playhead ?? 0;
        var spot = Layout.Locate(at) ?? Layout.Segments.Where(s => s.Kind == TimelineKind.Track && s.From >= at)
            .Select(s => ((int TrackIndex, double FileFraction)?)(s.TrackIndex, s.FileFrom)).FirstOrDefault();
        if (spot is not { } found)
        {
            return;
        }

        var track = _entry.Tracks[found.TrackIndex];
        var from = TimeSpan.FromSeconds(found.FileFraction * track.FileLength.TotalSeconds);
        await Context.Send(new PreviewSection(entry, track.Track, from, track.Start + track.Duration)).ConfigureAwait(true);
        _previewing = (found.TrackIndex, from.TotalSeconds);
        _previewTimer.Start();
        OnPropertyChanged(nameof(IsPreviewing));
    }

    private async Task StopPreviewAsync()
    {
        if (_previewing is null)
        {
            return;
        }

        _previewing = null;
        _previewTimer.Stop();
        OnPropertyChanged(nameof(IsPreviewing));
        await Context.RunAsync(() => Context.Send(new StopPreview())).ConfigureAwait(true);
    }

    private async Task PollPreviewAsync()
    {
        if (_previewing is not { } preview || _entry is null)
        {
            return;
        }

        var status = await Context.Query(new GetPreviewStatus()).ConfigureAwait(true);
        if (!status.IsPlaying)
        {
            await StopPreviewAsync().ConfigureAwait(true);
            return;
        }

        var track = _entry.Tracks[preview.Track];
        Playhead = Layout.TrackStart(preview.Track) + (preview.From - track.Start.TotalSeconds) + status.Position.TotalSeconds;
    }
}

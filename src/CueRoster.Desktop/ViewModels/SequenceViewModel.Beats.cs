using System.Diagnostics;
using CueRoster.Application.Playback;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;
using CueRoster.Domain.Teams;

namespace CueRoster.Desktop.ViewModels;

// The beat grid of the track at the play position: found from the music,
// tapped along while listening, or typed in. Cue points then snap to beats,
// and the timeline shows them. Also the timeline's zoom.
public sealed partial class SequenceViewModel
{
    private const int MaxTaps = 8;
    private static readonly TimeSpan TapReset = TimeSpan.FromSeconds(2);
    private readonly List<(TimeSpan At, TimeSpan FilePosition)> _taps = [];
    private readonly Stopwatch _tapClock = Stopwatch.StartNew();
    private bool _snapToBeat = true;
    private double _zoom = 1;
    private bool _isDetecting;

    /// <summary>Gets the track the beat settings are for: the one at the play position, as "2. Show".</summary>
    public string BeatTrackTitle => BeatTrack() is { } t ? Localizer.Format("Sequence_BeatTrack", $"{t.Index + 1}. {t.Track.Title}") : string.Empty;

    // The first beat of each track's grid, kept when the tempo is cleared.
    private readonly Dictionary<TrackId, TimeSpan> _firstBeats = [];

    /// <summary>Gets or sets the tempo of the track at the play position, in beats per minute; zero for none.</summary>
    public decimal Bpm
    {
        get => BeatTrack() is { } t && _beats.FirstOrDefault(b => b.Track == t.Track.Track) is { } grid ? (decimal)grid.Bpm : 0;
        set
        {
            if (BeatTrack() is not { } t)
            {
                return;
            }

            // While "120" is typed, "1" and "12" pass by: they must not remove the grid and lose its first beat.
            // Only zero removes it, and the first beat is remembered should a tempo come back.
            var bpm = (double)value;
            if (bpm > 0 && bpm < BeatGrid.MinBpm)
            {
                return;
            }

            if (_beats.FirstOrDefault(b => b.Track == t.Track.Track) is { } old)
            {
                _firstBeats[t.Track.Track] = old.FirstBeat;
            }

            var first = _firstBeats.GetValueOrDefault(t.Track.Track, t.Track.Start);
            SetBeats(t.Track.Track, bpm <= 0 ? null : new BeatGrid(t.Track.Track, Math.Min(bpm, BeatGrid.MaxBpm), first));
        }
    }

    /// <summary>Gets whether the track at the play position has a tempo.</summary>
    public bool HasBeats => Bpm > 0;

    /// <summary>Gets whether tempo is being found.</summary>
    public bool IsDetecting
    {
        get => _isDetecting;
        private set => SetProperty(ref _isDetecting, value);
    }

    /// <summary>Gets or sets whether cue points snap to the nearest beat when added or moved.</summary>
    public bool SnapToBeat
    {
        get => _snapToBeat;
        set => SetProperty(ref _snapToBeat, value);
    }

    /// <summary>Gets or sets how far the timeline is zoomed in: 1 shows the whole entry, up to 16.</summary>
    public double Zoom
    {
        get => _zoom;
        set => SetProperty(ref _zoom, Math.Clamp(value, 1, 16));
    }

    /// <summary>Gets the command that finds the tempo of the track at the play position from its music.</summary>
    public RelayCommand DetectTempoCommand { get; private set; } = null!;

    /// <summary>Gets the command that takes a tap of the beat (best while listening).</summary>
    public RelayCommand TapCommand { get; private set; } = null!;

    /// <summary>Gets the command that puts a beat at the play position (the grid moves, the tempo stays).</summary>
    public RelayCommand BeatHereCommand { get; private set; } = null!;

    private void InitializeBeatCommands()
    {
        DetectTempoCommand = new RelayCommand(() => Context.RunAsync(DetectTempoAsync), () => HasEntry);
        TapCommand = new RelayCommand(() => { Tap(); return Task.CompletedTask; }, () => HasEntry);
        BeatHereCommand = new RelayCommand(() =>
        {
            if (BeatTrack() is { } t && _beats.FirstOrDefault(b => b.Track == t.Track.Track) is { } grid && FilePositionAt(Playhead ?? 0) is { } at)
            {
                SetBeats(t.Track.Track, grid with { FirstBeat = Phase(at, grid.Interval) });
            }

            return Task.CompletedTask;
        });
    }

    /// <summary>A time on the timeline, on the nearest beat when snapping is on.</summary>
    private double Snapped(double seconds) => SnapToBeat ? Layout.Snap(seconds) : seconds;

    /// <summary>The beat settings follow the play position.</summary>
    private void RaiseBeats()
    {
        foreach (var name in new[] { nameof(BeatTrackTitle), nameof(Bpm), nameof(HasBeats) })
        {
            OnPropertyChanged(name);
        }
    }

    private async Task DetectTempoAsync()
    {
        if (BeatTrack() is not { } t)
        {
            return;
        }

        IsDetecting = true;
        try
        {
            var track = t.Track;
            var found = await Context.Query(new DetectTempo(track.ContentHash, track.FileLength, track.Start, track.Start + track.Duration)).ConfigureAwait(true);
            if (found is null)
            {
                await Context.Ui.ShowMessageAsync(Localizer.Get("Sequence_Tempo"), Localizer.Get("Sequence_NoTempo")).ConfigureAwait(true);
                return;
            }

            SetBeats(track.Track, new BeatGrid(track.Track, Math.Clamp(found.Bpm, BeatGrid.MinBpm, BeatGrid.MaxBpm), found.FirstBeat));
        }
        finally
        {
            IsDetecting = false;
        }
    }

    /// <summary>A tap: after two, the tempo is the average gap; the last tap is a beat.</summary>
    private void Tap()
    {
        if (BeatTrack() is not { } t || FilePositionAt(Playhead ?? 0) is not { } position)
        {
            return;
        }

        var now = _tapClock.Elapsed;
        if (_taps.Count > 0 && now - _taps[^1].At > TapReset)
        {
            _taps.Clear();
        }

        _taps.Add((now, position));
        if (_taps.Count > MaxTaps)
        {
            _taps.RemoveAt(0);
        }

        if (_taps.Count >= 2)
        {
            var interval = (_taps[^1].At - _taps[0].At).TotalSeconds / (_taps.Count - 1);
            var bpm = Math.Round(Math.Clamp(60 / interval, BeatGrid.MinBpm, BeatGrid.MaxBpm), 1);
            SetBeats(t.Track.Track, new BeatGrid(t.Track.Track, bpm, Phase(position, TimeSpan.FromMinutes(1 / bpm))));
        }
    }

    private void SetBeats(Domain.TrackId track, BeatGrid? grid)
    {
        _beats = [.. _beats.Where(b => b.Track != track)];
        if (grid is not null)
        {
            _beats.Add(grid);
        }

        RaiseBeats();
        Changed();
    }

    /// <summary>The track at the play position (or the first), with its index.</summary>
    private (int Index, Application.Queries.TrackView Track)? BeatTrack()
    {
        if (_entry is not { Tracks.Count: > 0 } entry)
        {
            return null;
        }

        var index = Layout.Locate(Playhead ?? 0)?.TrackIndex ?? 0;
        return (index, entry.Tracks[index]);
    }

    /// <summary>Where in its file the play position is.</summary>
    private TimeSpan? FilePositionAt(double seconds) =>
        _entry is { } entry && Layout.Locate(seconds) is { } spot
            ? TimeSpan.FromSeconds(spot.FileFraction * entry.Tracks[spot.TrackIndex].FileLength.TotalSeconds)
            : null;

    /// <summary>The first beat of a grid through <paramref name="beat"/>: the earliest one not before the file's start.</summary>
    private static TimeSpan Phase(TimeSpan beat, TimeSpan interval) =>
        TimeSpan.FromTicks(beat.Ticks % Math.Max(1, interval.Ticks));
}

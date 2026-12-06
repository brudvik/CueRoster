using Avalonia.Threading;
using CueRoster.Application.Playback;
using CueRoster.Desktop.Controls;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// Level meters and the waveform of what plays.
public sealed partial class PlaybackViewModel
{
    // 25 frames a second: smooth to the eye, and the query is a few numbers.
    private static readonly TimeSpan MeterInterval = TimeSpan.FromMilliseconds(40);

    // Meter ballistics like a desk's peak meter: up at once, down 24 dB a
    // second; the peak mark holds 1.5 s, then falls.
    private const double FallPerFrame = 24 * 0.04;
    private const int HoldFrames = 38;

    private DispatcherTimer? _meterTimer;
    private MeterSide _left, _right;
    private float[]? _waveform;
    private string? _waveformHash;

    /// <summary>Gets the sound section: master volume and equaliser.</summary>
    public MixerViewModel Mixer { get; private set; } = null!;

    /// <summary>Gets the left level, 0–1 of the meter's scale.</summary>
    public double LeftLevel => LevelMeter.ToFraction(_left.Level);

    /// <summary>Gets the right level, 0–1 of the meter's scale.</summary>
    public double RightLevel => LevelMeter.ToFraction(_right.Level);

    /// <summary>Gets the left recent peak, 0–1 of the meter's scale.</summary>
    public double LeftPeak => LevelMeter.ToFraction(_left.Peak);

    /// <summary>Gets the right recent peak, 0–1 of the meter's scale.</summary>
    public double RightPeak => LevelMeter.ToFraction(_right.Peak);

    /// <summary>Gets the waveform of the file that plays, or <see langword="null"/>.</summary>
    public float[]? Waveform
    {
        get => _waveform;
        private set => SetProperty(ref _waveform, value);
    }

    /// <summary>Gets where the track starts in its file, 0–1.</summary>
    public double WaveStart => _status?.Media is { FileLength.Ticks: > 0 } m ? (double)m.Start.Ticks / m.FileLength.Ticks : 0;

    /// <summary>Gets where the track ends in its file, 0–1.</summary>
    public double WaveEnd => _status is { Media: { FileLength.Ticks: > 0 } m } s ? Fraction(m, s.Length) : 1;

    /// <summary>Gets the play position in the file, 0–1.</summary>
    public double WavePosition => _status is { Media: { FileLength.Ticks: > 0 } m } s ? Fraction(m, s.Elapsed) : 0;

    /// <summary>Gets where in the file the entry reaches its maximum time, or <see langword="null"/>.</summary>
    public double? WaveMarker =>
        _status is { Media: { FileLength.Ticks: > 0 } m, MaxDuration: { } max } s
            ? Fraction(m, max - (s.EntryElapsed - s.Elapsed))
            : null;

    /// <summary>
    /// Gets the command that seeks to a clicked place in the waveform. Not
    /// while GO's program plays: a slip of the mouse must never jump a team's
    /// music mid-routine. Paused, single tracks and favorites can seek.
    /// </summary>
    public RelayCommand SeekCommand { get; private set; } = null!;

    private void CreateMeterCommands()
    {
        Mixer = new MixerViewModel(Context);
        SeekCommand = new RelayCommand(
            at => Context.RunAsync(() => SeekAsync(at)),
            () => !IsIdle && (IsPaused || _status?.Source != PlaybackSource.Program));
        _meterTimer = new DispatcherTimer(MeterInterval, DispatcherPriority.Render, async (_, _) => await PollMetersAsync().ConfigureAwait(true));
        _meterTimer.Start();
    }

    private async Task PollMetersAsync()
    {
        var levels = _hasEvent ? await Context.Query(new GetOutputLevels()).ConfigureAwait(true) : AudioLevels.Silent;
        var changed = _left.Update(levels.PeakLeft) | _right.Update(levels.PeakRight);
        if (changed)
        {
            OnPropertyChanged(nameof(LeftLevel));
            OnPropertyChanged(nameof(RightLevel));
            OnPropertyChanged(nameof(LeftPeak));
            OnPropertyChanged(nameof(RightPeak));
        }
    }

    /// <summary>Follows the status: loads the waveform when another file plays, and moves the play position.</summary>
    private async Task ApplyWaveformAsync(PlaybackStatus? status)
    {
        var hash = status?.Media?.ContentHash;
        if (hash != _waveformHash)
        {
            _waveformHash = hash;
            Waveform = null;
            var waveform = hash is null ? null : await Context.Query(new GetWaveform(hash)).ConfigureAwait(true);
            if (hash == _waveformHash)
            {
                Waveform = waveform;
            }
        }

        foreach (var name in new[] { nameof(WaveStart), nameof(WaveEnd), nameof(WavePosition), nameof(WaveMarker) })
        {
            OnPropertyChanged(name);
        }

        SeekCommand.RaiseCanExecuteChanged();
    }

    private async Task SeekAsync(object? at)
    {
        if (at is double fraction && _status?.Media is { } media)
        {
            await Context.Send(new SeekPlayback((media.FileLength * fraction) - media.Start)).ConfigureAwait(true);
        }
    }

    private static double Fraction(PlayingMedia media, TimeSpan fromStart) =>
        Math.Clamp((double)(media.Start + fromStart).Ticks / media.FileLength.Ticks, 0, 1);

    /// <summary>One side of the meter: the shown level and the held peak, in dBFS.</summary>
    private struct MeterSide
    {
        public double Level;
        public double Peak;
        private int _hold;

        /// <summary>Takes a new sample peak; returns whether anything on screen changes.</summary>
        public bool Update(float sample)
        {
            var db = sample > 0 ? 20 * Math.Log10(sample) : LevelMeter.FloorDb;
            var (level, peak) = (Level, Peak);
            Level = Math.Max(db, Math.Max(LevelMeter.FloorDb, Level - FallPerFrame));
            if (db >= Peak)
            {
                (Peak, _hold) = (db, HoldFrames);
            }
            else if (--_hold < 0)
            {
                Peak = Math.Max(LevelMeter.FloorDb, Peak - FallPerFrame);
            }

            return Math.Abs(level - Level) > 0.05 || Math.Abs(peak - Peak) > 0.05;
        }
    }
}

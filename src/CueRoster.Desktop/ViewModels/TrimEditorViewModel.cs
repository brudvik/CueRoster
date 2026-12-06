using Avalonia.Threading;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;

namespace CueRoster.Desktop.ViewModels;

/// <summary>
/// The track editor: the title, and the start and end points set by dragging
/// handles on the waveform or typing times, with listening on the preview
/// output (headphones) to the start and to the last seconds before the end.
/// </summary>
public sealed class TrimEditorViewModel : ViewModelBase, IDisposable
{
    /// <summary>How much "listen to the end" plays before the end point.</summary>
    public static readonly TimeSpan EndPreview = TimeSpan.FromSeconds(5);

    private const float SilenceLevel = 0.001f;   // as the native silence measurement: about -60 dBFS

    private readonly UiContext _context;
    private readonly EntryId _entry;
    private readonly TrackId _track;
    private readonly TimeSpan _fileLength;
    private readonly DispatcherTimer _timer;
    private float[]? _peaks;
    private double _start, _end, _position;
    private string _startText = string.Empty, _endText = string.Empty;
    private TimeSpan? _playingFrom;

    /// <summary>Creates the editor for a track and loads its waveform.</summary>
    /// <param name="context">Dispatcher and dialogs.</param>
    /// <param name="entry">The entry.</param>
    /// <param name="track">The track as shown.</param>
    public TrimEditorViewModel(UiContext context, EntryId entry, TrackView track)
    {
        ArgumentNullException.ThrowIfNull(track);
        (_context, _entry, _track) = (context, entry, track.Track);
        _fileLength = track.FileLength > TimeSpan.Zero ? track.FileLength : track.Start + track.Duration;
        Title = track.Title;
        FileName = track.FileName;
        SetPoints(track.Start, track.Start + track.Duration);
        PlayStartCommand = new RelayCommand(() => Play(StartTime, null));
        PlayEndCommand = new RelayCommand(() => Play(EndTime - EndPreview, EndTime));
        StopCommand = new RelayCommand(Stop);
        AutoTrimCommand = new RelayCommand(AutoTrim, () => _peaks is not null);
        WholeFileCommand = new RelayCommand(() =>
        {
            SetPoints(TimeSpan.Zero, _fileLength);
            return Task.CompletedTask;
        });
        _timer = new DispatcherTimer(TimeSpan.FromMilliseconds(80), DispatcherPriority.Background, async (_, _) => await FollowPreviewAsync().ConfigureAwait(true));
        _timer.Start();
        _ = context.RunAsync(async () =>
        {
            Peaks = await context.Query(new GetWaveform(track.ContentHash)).ConfigureAwait(true);
            AutoTrimCommand.RaiseCanExecuteChanged();
        });
    }

    /// <summary>Gets or sets the track title.</summary>
    public string Title { get; set; }

    /// <summary>Gets the file the track plays.</summary>
    public string FileName { get; }

    /// <summary>Gets the waveform, once read.</summary>
    public float[]? Peaks { get => _peaks; private set => SetProperty(ref _peaks, value); }

    /// <summary>Gets or sets the start point, 0–1 of the file (dragged on the waveform).</summary>
    public double Start
    {
        get => _start;
        set => SetPoints(Time(value), EndTime);
    }

    /// <summary>Gets or sets the end point, 0–1 of the file.</summary>
    public double End
    {
        get => _end;
        set => SetPoints(StartTime, Time(value));
    }

    /// <summary>Gets the preview's play position, 0–1 of the file.</summary>
    public double Position { get => _position; private set => SetProperty(ref _position, value); }

    /// <summary>Gets or sets the start point as text, <c>m:ss.f</c>.</summary>
    public string StartText
    {
        get => _startText;
        set
        {
            _startText = value;
            if (TimeText.TryParse(value, out var time))
            {
                SetPoints(time ?? TimeSpan.Zero, EndTime);
            }
        }
    }

    /// <summary>Gets or sets the end point as text; empty means the end of the file.</summary>
    public string EndText
    {
        get => _endText;
        set
        {
            _endText = value;
            if (TimeText.TryParse(value, out var time))
            {
                SetPoints(StartTime, time ?? _fileLength);
            }
        }
    }

    /// <summary>Gets the playing time between the points, and the file's length.</summary>
    public string LengthText => Localizer.Format("Trim_Length", TimeText.FormatPrecise(EndTime - StartTime), TimeText.Format(_fileLength));

    /// <summary>Gets the start point.</summary>
    public TimeSpan StartTime { get; private set; }

    /// <summary>Gets the end point.</summary>
    public TimeSpan EndTime { get; private set; }

    /// <summary>Gets the end point to save: <see langword="null"/> when it is the end of the file.</summary>
    public TimeSpan? EndToSave => _fileLength - EndTime < TimeSpan.FromMilliseconds(50) ? null : EndTime;

    /// <summary>Gets the command that plays from the start point.</summary>
    public RelayCommand PlayStartCommand { get; }

    /// <summary>Gets the command that plays the last seconds before the end point.</summary>
    public RelayCommand PlayEndCommand { get; }

    /// <summary>Gets the command that stops listening.</summary>
    public RelayCommand StopCommand { get; }

    /// <summary>Gets the command that trims silence at the start and end, keeping a little.</summary>
    public RelayCommand AutoTrimCommand { get; }

    /// <summary>Gets the command that uses the whole file.</summary>
    public RelayCommand WholeFileCommand { get; }

    /// <summary>Stops listening and updating.</summary>
    public void Dispose()
    {
        _timer.Stop();
        if (_playingFrom is not null)
        {
            _ = _context.RunAsync(() => _context.Send(new StopPreview()));
        }
    }

    private TimeSpan Time(double fraction) => _fileLength * Math.Clamp(fraction, 0, 1);

    private void SetPoints(TimeSpan start, TimeSpan end)
    {
        var minimum = TimeSpan.FromSeconds(0.5);
        end = TimeSpan.FromTicks(Math.Clamp(end.Ticks, minimum.Ticks, _fileLength.Ticks));
        start = TimeSpan.FromTicks(Math.Clamp(start.Ticks, 0, Math.Max(0, (end - minimum).Ticks)));
        (StartTime, EndTime) = (start, end);
        _start = _fileLength.Ticks > 0 ? (double)start.Ticks / _fileLength.Ticks : 0;
        _end = _fileLength.Ticks > 0 ? (double)end.Ticks / _fileLength.Ticks : 1;
        _startText = TimeText.FormatPrecise(start);
        _endText = TimeText.FormatPrecise(end);
        foreach (var name in new[] { nameof(Start), nameof(End), nameof(StartText), nameof(EndText), nameof(LengthText) })
        {
            OnPropertyChanged(name);
        }
    }

    /// <summary>
    /// Silence at the start or end, found in the waveform with the same rule
    /// as the music check: a second or more at the start, two at the end, and
    /// a little of it kept so a soft start or a ringing end is never cut.
    /// </summary>
    private Task AutoTrim()
    {
        if (_peaks is not { Length: > 0 } peaks)
        {
            return Task.CompletedTask;
        }

        var slice = _fileLength / peaks.Length;
        var first = Array.FindIndex(peaks, p => p > SilenceLevel);
        var last = Array.FindLastIndex(peaks, p => p > SilenceLevel);
        if (first < 0)
        {
            return Task.CompletedTask;
        }

        var lead = slice * first;
        var tail = slice * (peaks.Length - 1 - last);
        var start = lead >= TimeSpan.FromSeconds(1) ? lead - TimeSpan.FromSeconds(0.25) : TimeSpan.Zero;
        var end = tail >= TimeSpan.FromSeconds(2) ? _fileLength - tail + TimeSpan.FromSeconds(0.5) : _fileLength;
        SetPoints(start, end);
        return Task.CompletedTask;
    }

    private Task<bool> Play(TimeSpan from, TimeSpan? to) => _context.RunAsync(async () =>
    {
        from = from < StartTime ? StartTime : from;
        await _context.Send(new PreviewSection(_entry, _track, from, to ?? EndTime)).ConfigureAwait(true);
        _playingFrom = from;
    });

    private Task<bool> Stop() => _context.RunAsync(async () =>
    {
        await _context.Send(new StopPreview()).ConfigureAwait(true);
        _playingFrom = null;
        Position = 0;
    });

    private async Task FollowPreviewAsync()
    {
        if (_playingFrom is not { } from)
        {
            return;
        }

        var status = await _context.Query(new GetPreviewStatus()).ConfigureAwait(true);
        if (!status.IsPlaying && status.Title is null)
        {
            _playingFrom = null;
            Position = 0;
            return;
        }

        Position = _fileLength.Ticks > 0 ? Math.Clamp((double)(from + status.Position).Ticks / _fileLength.Ticks, 0, 1) : 0;
    }
}

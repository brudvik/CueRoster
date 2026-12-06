using System.Collections.ObjectModel;
using System.Diagnostics;
using Avalonia.Threading;
using CueRoster.Application.Outputs;
using CueRoster.Application.Playback;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Desktop.ViewModels.Outputs;

namespace CueRoster.Desktop.ViewModels;

// Rehearsal: the whole sequence on the headphones, as the show will run it:
// the wait, each track, the pauses, the stops (waiting for a rehearsal GO)
// and the cue points, listed as they pass. With "send to outputs" the cue
// points also reach the lighting desk, so a technician can check the cues
// without the hall's speakers. Driven by a clock on the timeline; fades and
// crossfades are heard as in the show (SequenceViewModel.RehearsalFades.cs).
public sealed partial class SequenceViewModel
{
    private const int RehearsalLogLength = 60;
    private readonly Stopwatch _rehearsalClock = new();
    private DispatcherTimer? _rehearsalTimer;
    private double _rehearsalFrom;
    private double _rehearsalLast;
    private int? _rehearsalTrack;
    private bool _isRehearsing;
    private bool _isRehearsalHeld;
    private bool _rehearsalToOutputs;
    private bool _rehearsalBusy;

    /// <summary>Gets whether a rehearsal runs.</summary>
    public bool IsRehearsing
    {
        get => _isRehearsing;
        private set => SetProperty(ref _isRehearsing, value);
    }

    /// <summary>Gets whether the rehearsal waits at a stop for GO.</summary>
    public bool IsRehearsalHeld
    {
        get => _isRehearsalHeld;
        private set => SetProperty(ref _isRehearsalHeld, value);
    }

    /// <summary>Gets or sets whether the rehearsal's signals go to the show outputs too (off by default).</summary>
    public bool RehearsalToOutputs
    {
        get => _rehearsalToOutputs;
        set => SetProperty(ref _rehearsalToOutputs, value);
    }

    /// <summary>Gets the signals of the rehearsal, newest first.</summary>
    public ObservableCollection<SignalLine> RehearsalLog { get; } = [];

    /// <summary>Gets the command that rehearses from the play position (from GO when it is at the end).</summary>
    public RelayCommand RehearseCommand { get; private set; } = null!;

    /// <summary>Gets the command that goes on after a stop in the rehearsal.</summary>
    public RelayCommand RehearsalGoCommand { get; private set; } = null!;

    /// <summary>Gets the command that ends the rehearsal.</summary>
    public RelayCommand StopRehearsalCommand { get; private set; } = null!;

    private void InitializeRehearsal()
    {
        _rehearsalTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(50), DispatcherPriority.Background, async (_, _) => await RehearsalTickAsync().ConfigureAwait(true));
        _rehearsalTimer.Stop();
        RehearseCommand = new RelayCommand(StartRehearsalAsync, () => HasEntry);
        RehearsalGoCommand = new RelayCommand(() =>
        {
            if (IsRehearsalHeld)
            {
                IsRehearsalHeld = false;
                RunFrom(_rehearsalLast);
            }

            return Task.CompletedTask;
        });
        StopRehearsalCommand = new RelayCommand(StopRehearsalAsync);
    }

    private async Task StartRehearsalAsync()
    {
        await StopPreviewAsync().ConfigureAwait(true);
        var from = Playhead is { } at && at < Layout.Length - 0.5 ? at : 0;
        RehearsalLog.Clear();
        IsRehearsing = true;
        IsRehearsalHeld = false;
        _rehearsalTrack = null;
        _rehearsalFadingOut = false;
        _rehearsalLast = from - 0.001;
        if (from <= 0)
        {
            await SignalAsync(ShowSignalKind.EntryStarted, null, null).ConfigureAwait(true);
        }

        RunFrom(from);
        _rehearsalTimer!.Start();
    }

    /// <summary>A click on the timeline during a rehearsal moves it there.</summary>
    private void JumpRehearsal(double seconds)
    {
        IsRehearsalHeld = false;
        _rehearsalTrack = null;   // the track at the new place starts from there
        _rehearsalFadingOut = false;
        _rehearsalLast = seconds - 0.001;
        RunFrom(seconds);
    }

    private void RunFrom(double seconds)
    {
        _rehearsalFrom = seconds;
        _rehearsalClock.Restart();
    }

    private async Task StopRehearsalAsync()
    {
        if (!IsRehearsing)
        {
            return;
        }

        _rehearsalTimer!.Stop();
        _rehearsalClock.Reset();
        IsRehearsing = false;
        IsRehearsalHeld = false;
        _rehearsalTrack = null;
        await Context.RunAsync(() => Context.Send(new StopPreview())).ConfigureAwait(true);
    }

    private async Task RehearsalTickAsync()
    {
        // The timer fires again while a step waits for the player: one step at a time.
        if (_rehearsalBusy)
        {
            return;
        }

        _rehearsalBusy = true;
        try
        {
            await RehearsalStepAsync().ConfigureAwait(true);
        }
        finally
        {
            _rehearsalBusy = false;
        }
    }

    private async Task RehearsalStepAsync()
    {
        if (!IsRehearsing || IsRehearsalHeld || _entry is null || _entryId is not { } entry)
        {
            return;
        }

        var at = _rehearsalFrom + _rehearsalClock.Elapsed.TotalSeconds;
        var before = _rehearsalLast;

        // A stop passed: wait there for GO, in silence.
        if (Layout.Segments.FirstOrDefault(s => s.Kind == TimelineKind.Hold && s.From > before && s.From <= at) is { } hold)
        {
            (_rehearsalLast, Playhead, _rehearsalTrack) = (hold.From, hold.From, null);
            IsRehearsalHeld = true;
            _rehearsalClock.Stop();
            await Context.RunAsync(() => Context.Send(new StopPreview())).ConfigureAwait(true);
            await SignalAsync(ShowSignalKind.HoldStarted, _entry.Tracks[hold.TrackIndex], null).ConfigureAwait(true);
            return;
        }

        foreach (var cue in Layout.Cues.Where(c => c.At > before && c.At <= at).ToList())
        {
            var row = Cues.FirstOrDefault(c => c.Id == cue.Id);
            var spot = Layout.Locate(cue.At);
            await SignalAsync(ShowSignalKind.CuePoint, spot is { } s ? _entry.Tracks[s.TrackIndex] : null, row).ConfigureAwait(true);
        }

        _rehearsalLast = at;
        Playhead = Math.Min(at, Layout.Length);
        if (at >= Layout.Length)
        {
            await SignalAsync(ShowSignalKind.EntryEnded, null, null).ConfigureAwait(true);
            await StopRehearsalAsync().ConfigureAwait(true);
            return;
        }

        var playing = Layout.Locate(at);
        if (playing?.TrackIndex != _rehearsalTrack)
        {
            _rehearsalTrack = playing?.TrackIndex;
            _rehearsalFadingOut = false;
            if (playing is { } p)
            {
                var track = _entry.Tracks[p.TrackIndex];
                var from = TimeSpan.FromSeconds(p.FileFraction * track.FileLength.TotalSeconds);
                var section = new PreviewSection(entry, track.Track, from, track.Start + track.Duration, RehearsalFadeIn(p.TrackIndex, at));
                if (!await Context.RunAsync(() => Context.Send(section)).ConfigureAwait(true))
                {
                    await StopRehearsalAsync().ConfigureAwait(true);   // no headphones set up: the message says so
                    return;
                }

                await SignalAsync(ShowSignalKind.TrackStarted, track, null).ConfigureAwait(true);
            }
            else
            {
                await Context.RunAsync(() => Context.Send(new StopPreview())).ConfigureAwait(true);   // a wait or a pause
            }
        }

        await RehearsalFadeOutAsync(at).ConfigureAwait(true);
    }

    /// <summary>Lists a signal of the rehearsal, and sends it to the outputs when asked to.</summary>
    private async Task SignalAsync(ShowSignalKind kind, Application.Queries.TrackView? track, CueRow? cue)
    {
        var signal = new ShowSignal(kind, DateTimeOffset.Now, null, null, _entryId?.Value, track?.Track.Value, _team, track?.Title, cue?.Name)
        {
            CueKind = cue is null ? null : (Domain.Teams.CueKind)cue.KindIndex,
            Value = string.IsNullOrWhiteSpace(cue?.Value) ? null : cue.Value.Trim(),
        };
        var parts = new[] { track?.Title, cue?.Name, signal.Value }.Where(p => !string.IsNullOrEmpty(p));
        RehearsalLog.Insert(0, new SignalLine(FormatTime(Playhead ?? 0), OutputsViewModel.NameOf(kind), string.Join(" · ", parts)));
        while (RehearsalLog.Count > RehearsalLogLength)
        {
            RehearsalLog.RemoveAt(RehearsalLog.Count - 1);
        }

        if (RehearsalToOutputs)
        {
            await Context.RunAsync(() => Context.Send(new SendRehearsalSignal(signal))).ConfigureAwait(true);
        }
    }
}

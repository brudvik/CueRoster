using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;

namespace CueRoster.Desktop.ViewModels;

// What the playback panel shows: title, clocks, the max-time meter and what is next.
public sealed partial class PlaybackViewModel
{
    private PlaybackStatus? _status;
    private ProgramItemId? _lastNextItem;
    private int _lastNextTrack = -1;
    private ProgramItemId? _lastCurrentItem;
    private string _nextText = string.Empty;

    /// <summary>Gets whether nothing is loaded.</summary>
    public bool IsIdle => _status is null || _status.State == PlaybackState.Idle;

    /// <summary>Gets whether something is playing (not paused).</summary>
    public bool IsPlaying => _status?.State == PlaybackState.Playing;

    /// <summary>Gets whether something is paused.</summary>
    public bool IsPaused => _status?.State == PlaybackState.Paused;

    /// <summary>Gets what the pause button does now: "Pause", or "Resume" while paused.</summary>
    public string PauseText => Localizer.Get(IsPaused ? "Cmd_Resume" : "Cmd_Pause");

    /// <summary>Gets whether a zone is chosen, so GO has a program to play.</summary>
    public bool HasZone => _selectedZone is not null;

    /// <summary>Gets whether to show the "ready" card: a zone is chosen, nothing plays and no break counts down.</summary>
    public bool ShowReady => IsIdle && HasZone && !HasBreak && !IsWaiting;

    /// <summary>Gets whether to show the "choose a zone" card.</summary>
    public bool ShowChooseZone => !HasZone;

    /// <summary>Gets the state as a short label: PLAYING, PAUSED or READY.</summary>
    public string StateText => Localizer.Get(IsPlaying ? "Playback_StatePlaying" : IsPaused ? "Playback_StatePaused" : "Playback_StateReady");

    /// <summary>Gets the team or favorite playing, or "Nothing is playing".</summary>
    public string Title => _status?.Title ?? Localizer.Get("Playback_Idle");

    /// <summary>Gets the entry and track, or why it plays.</summary>
    public string Detail => _status?.Source switch
    {
        PlaybackSource.Favorite => Localizer.Get("Playback_Favorite"),
        PlaybackSource.SingleTrack => $"{_status.Detail} · {Localizer.Get("Playback_Single")}",
        _ => _status?.Detail ?? string.Empty,
    };

    /// <summary>Gets the elapsed time of the track.</summary>
    public string ElapsedText => TimeText.Format(_status?.Elapsed ?? TimeSpan.Zero);

    /// <summary>Gets the remaining time of the track, as "−m:ss".</summary>
    public string RemainingText => IsIdle ? string.Empty : $"−{TimeText.Format(_status!.Remaining)}";

    /// <summary>Gets the track's progress, 0–100.</summary>
    public double Progress => _status is { Length.Ticks: > 0 } s ? 100.0 * s.Elapsed.Ticks / s.Length.Ticks : 0;

    /// <summary>Gets whether the entry playing has a maximum time.</summary>
    public bool HasMax => !IsIdle && _status!.MaxDuration is not null;

    /// <summary>Gets the time used by the entry against its maximum, such as "2:31 / max 3:00".</summary>
    public string MaxText => HasMax
        ? $"{TimeText.Format(_status!.EntryElapsed)} / {Localizer.Format("Program_Max", TimeText.Format(_status.MaxDuration))}"
        : string.Empty;

    /// <summary>Gets the share of the maximum time used, 0–100 (capped).</summary>
    public double MaxProgress => HasMax
        ? Math.Min(100.0, 100.0 * _status!.EntryElapsed.Ticks / _status.MaxDuration!.Value.Ticks)
        : 0;

    /// <summary>Gets whether the entry has gone over its maximum time.</summary>
    public bool IsOverMax => _status?.IsOverMaxDuration ?? false;

    /// <summary>Gets what GO starts next.</summary>
    public string NextText
    {
        get => _nextText;
        private set => SetProperty(ref _nextText, value);
    }

    private async Task PollAsync()
    {
        await PollPreviewAsync().ConfigureAwait(true);
        await PollBreakAsync().ConfigureAwait(true);
        if (!_hasEvent)
        {
            Apply(null);
            await ApplyWaveformAsync(null).ConfigureAwait(true);
            NextText = string.Empty;
            DelayText = string.Empty;
            return;
        }

        var status = await Context.Query(new GetPlaybackStatus()).ConfigureAwait(true);
        Apply(status);
        await ApplyWaveformAsync(status).ConfigureAwait(true);
        if (status.NextItem != _lastNextItem || status.NextTrackIndex != _lastNextTrack || status.CurrentItem != _lastCurrentItem)
        {
            _lastNextItem = status.NextItem;
            _lastNextTrack = status.NextTrackIndex;
            _lastCurrentItem = status.CurrentItem;
            NextText = await DescribeNextAsync(status).ConfigureAwait(true);
            CueChanged?.Invoke(this, status);
            RefreshScheduleSoon();
        }

        await PollScheduleAsync(status).ConfigureAwait(true);
    }

    private void Apply(PlaybackStatus? status)
    {
        var wasIdle = IsIdle;
        _status = status;
        ApplyOutput(status);
        RaiseSequence();
        foreach (var name in new[]
                 {
                     nameof(IsPlaying), nameof(IsPaused), nameof(IsIdle), nameof(Title), nameof(Detail),
                     nameof(ElapsedText), nameof(RemainingText), nameof(Progress), nameof(HasMax),
                     nameof(MaxText), nameof(MaxProgress), nameof(IsOverMax), nameof(ShowReady), nameof(ShowChooseZone),
                     nameof(HasZone), nameof(StateText), nameof(PauseText),
                 })
        {
            OnPropertyChanged(name);
        }

        if (wasIdle != IsIdle)
        {
            PauseCommand.RaiseCanExecuteChanged();
            FadeOutCommand.RaiseCanExecuteChanged();
            StopCommand.RaiseCanExecuteChanged();
        }
    }

    private async Task<string> DescribeNextAsync(PlaybackStatus status)
    {
        if (status.Zone is not { } zone)
        {
            return string.Empty;
        }

        if (status.NextItem is not { } next)
        {
            return Localizer.Get("Playback_NoNext");
        }

        var view = await Context.Query(new GetRunOrder(zone)).ConfigureAwait(true);
        var line = view.Lines.FirstOrDefault(l => l.Item == next);
        if (line?.Entry is not { } entry)
        {
            return line?.BreakLabel ?? string.Empty;
        }

        var text = $"{entry.TeamName} – {entry.Title}";
        return entry.Tracks.Count > 1
            ? $"{text} · {Localizer.Format("Playback_TrackOf", status.NextTrackIndex + 1, entry.Tracks.Count)}"
            : text;
    }
}

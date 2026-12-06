using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// An entry running as a sequence: the countdown while it waits (after GO, or
// in a pause between tracks) and a badge while its tracks play.
public sealed partial class PlaybackViewModel
{
    /// <summary>Gets whether a sequence's track waits to start.</summary>
    public bool IsWaiting => _status?.Waiting is not null;

    /// <summary>Gets what waits: "Starts in" after GO, "Next track in" in a pause, "Stopped" at a stop.</summary>
    public string WaitTitle => _status?.Waiting is { } w
        ? Localizer.Get(w.IsHold ? "Playback_Held" : w.IsFirst ? "Playback_StartsIn" : "Playback_NextTrackIn")
        : string.Empty;

    /// <summary>Gets whether the wait has a time (a stop waits for GO with none).</summary>
    public bool IsTimedWait => _status?.Waiting is { IsHold: false };

    /// <summary>Gets the time left of the wait, such as "0:04".</summary>
    public string WaitTimeText => _status?.Waiting is { } w ? TimeText.Format(w.Left + TimeSpan.FromSeconds(0.999)) : string.Empty;

    /// <summary>Gets the team and the track that will start.</summary>
    public string WaitDetail => _status?.Waiting is { } w
        ? w.IsHold ? Localizer.Format("Playback_HeldNext", w.Track) : $"{w.Team} · {w.Track}"
        : string.Empty;

    /// <summary>Gets whether the line on the floor runs as a sequence (its tracks follow on their own).</summary>
    public bool InSequence => _status?.InSequence ?? false;

    /// <summary>Gets whether a stop of the sequence (one waiting for GO, or the end) is coming up.</summary>
    public bool HasStopAhead => _status?.Ahead is not null;

    /// <summary>Gets the reminder, such as "Stop in 0:08 – then GO" or "The end in 0:08".</summary>
    public string StopAheadText => _status?.Ahead is { } ahead
        ? Localizer.Format(ahead.IsEnd ? "Playback_EndAhead" : "Playback_StopAhead", TimeText.Format(ahead.In + TimeSpan.FromSeconds(0.999)))
        : string.Empty;

    private void RaiseSequence()
    {
        foreach (var name in new[] { nameof(IsWaiting), nameof(IsTimedWait), nameof(WaitTitle), nameof(WaitTimeText), nameof(WaitDetail), nameof(InSequence),
                     nameof(HasStopAhead), nameof(StopAheadText) })
        {
            OnPropertyChanged(name);
        }
    }
}

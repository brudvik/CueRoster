using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// An entry running as a sequence: the countdown while it waits (after GO, or
// in a pause between tracks) and a badge while its tracks play.
public sealed partial class PlaybackViewModel
{
    /// <summary>Gets whether a sequence's track waits to start.</summary>
    public bool IsWaiting => _status?.Waiting is not null;

    /// <summary>Gets what waits: "Starts in" after GO, "Next track in" in a pause.</summary>
    public string WaitTitle => _status?.Waiting is { } w
        ? Localizer.Get(w.IsFirst ? "Playback_StartsIn" : "Playback_NextTrackIn")
        : string.Empty;

    /// <summary>Gets the time left of the wait, such as "0:04".</summary>
    public string WaitTimeText => _status?.Waiting is { } w ? TimeText.Format(w.Left + TimeSpan.FromSeconds(0.999)) : string.Empty;

    /// <summary>Gets the team and the track that will start.</summary>
    public string WaitDetail => _status?.Waiting is { } w ? $"{w.Team} · {w.Track}" : string.Empty;

    /// <summary>Gets whether the line on the floor runs as a sequence (its tracks follow on their own).</summary>
    public bool InSequence => _status?.InSequence ?? false;

    private void RaiseSequence()
    {
        foreach (var name in new[] { nameof(IsWaiting), nameof(WaitTitle), nameof(WaitTimeText), nameof(WaitDetail), nameof(InSequence) })
        {
            OnPropertyChanged(name);
        }
    }
}

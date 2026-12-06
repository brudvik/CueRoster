using CueRoster.Application.Playback;
using CueRoster.Domain.Teams;

namespace CueRoster.Desktop.ViewModels;

// Rehearsal fades: the headphones fade as the hall will hear it. A crossfade
// brings the next track in while the last goes out, the first track fades in
// and the last fades out, all with the sequence's curve.
public sealed partial class SequenceViewModel
{
    private bool _rehearsalFadingOut;

    /// <summary>
    /// The fade a track starting at <paramref name="at"/> comes in with: the
    /// rest of the crossfade into it, or of the sequence's fade in on the first
    /// track; <see langword="null"/> when it starts at full level.
    /// </summary>
    private PreviewFade? RehearsalFadeIn(int trackIndex, double at)
    {
        var curve = (FadeCurve)CurveIndex;
        if (Layout.Segments.FirstOrDefault(s => s.Kind == TimelineKind.Crossfade && s.TrackIndex == trackIndex && at >= s.From && at < s.To) is { } crossfade)
        {
            return new PreviewFade(TimeSpan.FromSeconds(crossfade.To - at), curve);
        }

        var fadeEnd = Layout.TrackStart(trackIndex) + (double)FadeIn;
        return trackIndex == 0 && FadeIn > 0 && at < fadeEnd ? new PreviewFade(TimeSpan.FromSeconds(fadeEnd - at), curve) : null;
    }

    /// <summary>Starts the end fade on the headphones once the rehearsal is inside it (also after a jump into it).</summary>
    private async Task RehearsalFadeOutAsync(double at)
    {
        if (_rehearsalFadingOut || _rehearsalTrack is null
            || Layout.Segments.FirstOrDefault(s => s.Kind == TimelineKind.FadeOut && at >= s.From && at < s.To) is not { } fade)
        {
            return;
        }

        _rehearsalFadingOut = true;
        var preview = new PreviewFade(TimeSpan.FromSeconds(fade.To - at), (FadeCurve)CurveIndex);
        await Context.RunAsync(() => Context.Send(new FadeOutPreview(preview))).ConfigureAwait(true);
    }
}

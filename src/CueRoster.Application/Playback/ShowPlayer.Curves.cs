using CueRoster.Domain.Teams;

namespace CueRoster.Application.Playback;

// Fades with a shape (see CurvedFades), stepped on by Tick.
public sealed partial class ShowPlayer
{
    private CurvedFades? _curveFades;

    private CurvedFades Curves => _curveFades ??= new CurvedFades(_clock);

    /// <summary>Fades <paramref name="clip"/> from <paramref name="from"/> to <paramref name="to"/> with <paramref name="curve"/>'s shape.</summary>
    private void Fade(IAudioClip clip, float from, float to, TimeSpan duration, FadeCurve curve) =>
        Curves.Fade(clip, from, to, duration, curve);

    /// <summary>Moves every curved fade one step on.</summary>
    private void TickCurves(DateTimeOffset now) => Curves.Tick(now);

    /// <summary>Forgets the fades of a clip that is released.</summary>
    private void DropCurves(IAudioClip clip) => Curves.Drop(clip);
}

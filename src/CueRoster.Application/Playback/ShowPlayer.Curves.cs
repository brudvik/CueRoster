using CueRoster.Domain.Teams;

namespace CueRoster.Application.Playback;

// Fades with a shape. The sound engine fades in a straight line, so a curved
// fade is followed one tick at a time: each tick starts a short straight fade
// to where the curve is one tick later. At 40 ms steps no one hears the joins.
public sealed partial class ShowPlayer
{
    private readonly List<CurvedFade> _curves = [];

    /// <summary>Fades <paramref name="clip"/> from <paramref name="from"/> to <paramref name="to"/> with <paramref name="curve"/>'s shape.</summary>
    private void Fade(IAudioClip clip, float from, float to, TimeSpan duration, FadeCurve curve)
    {
        _curves.RemoveAll(c => ReferenceEquals(c.Clip, clip));
        if (curve == FadeCurve.Linear || duration <= PlaybackTicker.Interval)
        {
            var length = duration > TimeSpan.Zero ? duration : TimeSpan.FromMilliseconds(1);
            if (to > from)
            {
                clip.FadeFrom(from, to, length);   // a fade in starts at its own level, not where the last one ended
            }
            else
            {
                clip.FadeTo(to, length);           // a fade out goes on from where it is, without a jump
            }

            return;
        }

        var fade = new CurvedFade(clip, from, to, _clock.GetUtcNow(), duration);
        _curves.Add(fade);
        Step(fade, fade.Start);
    }

    /// <summary>Moves every curved fade one step on; a finished one is dropped.</summary>
    private void TickCurves(DateTimeOffset now)
    {
        foreach (var fade in _curves.ToList())
        {
            if (now >= fade.Start + fade.Duration)
            {
                _curves.Remove(fade);
                continue;
            }

            Step(fade, now);
        }
    }

    /// <summary>Forgets the fades of a clip that is released.</summary>
    private void DropCurves(IAudioClip clip) => _curves.RemoveAll(c => ReferenceEquals(c.Clip, clip));

    private static void Step(CurvedFade fade, DateTimeOffset now)
    {
        // Every step names its own start: miniaudio applies a fade on the audio
        // thread, so "from where it is" could still mean before the last step.
        var step = PlaybackTicker.Interval;
        var from = Gain(fade, Math.Min(1, (now - fade.Start) / fade.Duration));
        var to = Gain(fade, Math.Min(1, (now - fade.Start + step) / fade.Duration));
        fade.Clip.FadeFrom(from, to, step);
    }

    /// <summary>The fade level at <paramref name="progress"/> (0–1). Equal power: the squares of two crossfading levels add up to 1.</summary>
    private static float Gain(CurvedFade fade, double progress) =>
        (float)(fade.To < fade.From
            ? fade.To + ((fade.From - fade.To) * Math.Cos(progress * Math.PI / 2))
            : fade.From + ((fade.To - fade.From) * Math.Sin(progress * Math.PI / 2)));

    private sealed record CurvedFade(IAudioClip Clip, float From, float To, DateTimeOffset Start, TimeSpan Duration);
}

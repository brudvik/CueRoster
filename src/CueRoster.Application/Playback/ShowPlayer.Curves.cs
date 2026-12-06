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
            clip.FadeTo(to, duration > TimeSpan.Zero ? duration : TimeSpan.FromMilliseconds(1));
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
        var step = PlaybackTicker.Interval;
        var progress = Math.Min(1, (now - fade.Start + step) / fade.Duration);

        // Equal power: the sum of the squares of two crossfading volumes stays 1.
        var gain = fade.To < fade.From
            ? fade.To + ((fade.From - fade.To) * Math.Cos(progress * Math.PI / 2))
            : fade.From + ((fade.To - fade.From) * Math.Sin(progress * Math.PI / 2));
        fade.Clip.FadeTo((float)gain, step);
    }

    private sealed record CurvedFade(IAudioClip Clip, float From, float To, DateTimeOffset Start, TimeSpan Duration);
}

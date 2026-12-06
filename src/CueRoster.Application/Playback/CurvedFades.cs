using CueRoster.Domain.Teams;

namespace CueRoster.Application.Playback;

/// <summary>
/// Fades with a shape, for the show and the preview alike. The sound engine
/// fades in a straight line, so a curved fade is followed one tick at a time:
/// each tick starts a short straight fade to where the curve is one tick
/// later. At 40 ms steps no one hears the joins. Not thread-safe: the owner
/// calls it under its own lock.
/// </summary>
/// <param name="clock">Times the fades.</param>
internal sealed class CurvedFades(TimeProvider clock)
{
    private readonly List<CurvedFade> _fades = [];

    /// <summary>Gets whether no curved fade is running, so nothing needs a tick.</summary>
    public bool IsEmpty => _fades.Count == 0;

    /// <summary>Fades <paramref name="clip"/> from <paramref name="from"/> to <paramref name="to"/> with <paramref name="curve"/>'s shape.</summary>
    /// <param name="clip">The clip.</param>
    /// <param name="from">The fade level to start at (a fade out goes on from where it is).</param>
    /// <param name="to">The fade level to end at.</param>
    /// <param name="duration">How long it takes.</param>
    /// <param name="curve">The shape.</param>
    public void Fade(IAudioClip clip, float from, float to, TimeSpan duration, FadeCurve curve)
    {
        Drop(clip);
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

        var fade = new CurvedFade(clip, from, to, clock.GetUtcNow(), duration);
        _fades.Add(fade);
        Step(fade, fade.Start);
    }

    /// <summary>Moves every curved fade one step on; a finished one is dropped.</summary>
    /// <param name="now">The time now.</param>
    public void Tick(DateTimeOffset now)
    {
        foreach (var fade in _fades.ToList())
        {
            if (now >= fade.Start + fade.Duration)
            {
                _fades.Remove(fade);
                continue;
            }

            Step(fade, now);
        }
    }

    /// <summary>Forgets the fades of a clip, such as one that is released.</summary>
    /// <param name="clip">The clip.</param>
    public void Drop(IAudioClip clip) => _fades.RemoveAll(c => ReferenceEquals(c.Clip, clip));

    /// <summary>Forgets every fade.</summary>
    public void Clear() => _fades.Clear();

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

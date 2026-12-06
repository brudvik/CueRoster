using CueRoster.Domain;

namespace CueRoster.Application.Playback;

/// <summary>A stop coming up in a sequence, so the operator is ready for it.</summary>
/// <param name="In">How long until the music stops.</param>
/// <param name="IsEnd">Whether it is the end of the entry (otherwise a stop waiting for GO).</param>
public sealed record StopAhead(TimeSpan In, bool IsEnd);

// The reminder before a sequence stops: at a stop that waits for GO, or at
// the end of its last track. A sequence runs by itself, so without it the
// operator could miss the moment their GO is needed.
public sealed partial class ShowPlayer
{
    /// <summary>How long before a stop the player starts reminding.</summary>
    public static readonly TimeSpan StopReminder = TimeSpan.FromSeconds(15);

    /// <summary>The stop coming up within <see cref="StopReminder"/>, or <see langword="null"/>.</summary>
    private StopAhead? Ahead(CompetitionEvent? evt, ZoneId? zone, NowPlaying playing, TimeSpan remaining)
    {
        if (evt is null || zone is not { } z || playing.Source != PlaybackSource.Program || remaining > StopReminder
            || !playing.Clip.IsPlaying)
        {
            return null;
        }

        var cues = Cue.Build(evt, z);
        var index = cues.ToList().FindIndex(c => c.Item == _currentItem && c.Track?.Id == playing.Track);
        if (index < 0 || cues[index].Entry?.Sequence is not { } sequence)
        {
            return null;
        }

        if (NextInSequence(cues, index) is { } next)
        {
            return sequence.TransitionInto(cues[next].Track!.Id).Hold ? new StopAhead(remaining, false) : null;
        }

        var isLast = index + 1 >= cues.Count || cues[index + 1].Item != cues[index].Item;
        return isLast ? new StopAhead(remaining, true) : null;
    }
}

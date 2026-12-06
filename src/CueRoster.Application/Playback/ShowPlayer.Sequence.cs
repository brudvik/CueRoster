using CueRoster.Domain;
using CueRoster.Domain.Teams;

namespace CueRoster.Application.Playback;

// An entry's sequence: the wait after GO, tracks following each other with a
// pause or a crossfade, the end fade and cue points. Driven by Tick.
public sealed partial class ShowPlayer
{
    private readonly HashSet<Guid> _firedCuePoints = [];
    private PendingCue? _pending;
    private bool _endFadeStarted;

    /// <summary>
    /// Starts the cue at <paramref name="index"/>, or (for the first track of a
    /// sequence with a wait) arms it, and moves the cursor.
    /// </summary>
    private void GoLocked(CompetitionEvent evt, IReadOnlyList<Cue> cues, int index)
    {
        var cue = cues[index];

        // GO during a wait starts the waiting cue at once.
        var waited = _pending is { } pending && pending.Item == cue.Item && pending.TrackIndex == cue.TrackIndex;
        _pending = null;
        if (!waited && cue is { TrackIndex: 0, Track: not null, Entry.Sequence.StartDelay: var delay } && delay > TimeSpan.Zero)
        {
            // Preload first: opening the sound device the first time resets the player.
            StopCurrent(TimeSpan.Zero);
            PreloadCue(cues, index);
            StartLine(cue, delay);
            _cursor = CueCursor.At(cues, index);
            _pending = new PendingCue(cue.Item, 0, _clock.GetUtcNow() + delay);
            Emit(ShowSignalKind.WaitStarted, cue.Item, cue.Entry, cue.Track, duration: delay);
            return;
        }

        StartCue(evt, cues, index, TimeSpan.Zero);
    }

    /// <summary>Starts the cue at <paramref name="index"/>; what played stops, or fades over <paramref name="fade"/>.</summary>
    private void StartCue(CompetitionEvent evt, IReadOnlyList<Cue> cues, int index, TimeSpan fade)
    {
        var cue = cues[index];
        var curve = cue.Entry?.Sequence?.Curve ?? FadeCurve.Linear;
        StopCurrent(fade, curve);
        if (cue is { Entry: { } entry, Track: { } track })
        {
            // Start before moving the cursor: if the file is missing, GO
            // can be pressed again after the problem is fixed.
            StartTrack(evt, entry, track, PlaybackSource.Program);
            FadeIn(entry.Sequence, cue.TrackIndex, fade);
        }

        if (cue.Item != _currentItem)
        {
            StartLine(cue, null);
        }

        if (cue.Track is not null)
        {
            Emit(ShowSignalKind.TrackStarted, cue.Item, cue.Entry, cue.Track);
        }

        _currentItem = cue.Item;
        _cursor = CueCursor.AfterPlayed(cues, index);
        PreloadCue(cues, index + 1);
    }

    /// <summary>
    /// Fades the track just started in: over a crossfade's length, or the
    /// sequence's fade in on its first track.
    /// </summary>
    private void FadeIn(EntrySequence? sequence, int trackIndex, TimeSpan crossfade)
    {
        var length = crossfade > TimeSpan.Zero ? crossfade : trackIndex == 0 ? sequence?.FadeIn : null;
        if (sequence is null || length is not { } fade || fade <= TimeSpan.Zero || _now is not { } started)
        {
            return;
        }

        // The volume stays at the loudness level: the fade level (0 to 1) multiplies it.
        Fade(started.Clip, 0f, 1f, fade, sequence.Curve);
    }

    /// <summary>
    /// A new line is on the floor. Its clock starts here: the second track of
    /// the same entry does not restart it (the schedule uses it).
    /// </summary>
    private void StartLine(Cue cue, TimeSpan? wait)
    {
        _currentStartedAt = _clock.GetLocalNow();
        _currentItem = cue.Item;
        if (cue.Entry is null)
        {
            Emit(ShowSignalKind.BreakStarted, cue.Item, null, null, cue.BreakLabel);
        }
        else
        {
            Emit(ShowSignalKind.EntryStarted, cue.Item, cue.Entry, null, duration: wait);
        }
    }

    /// <summary>Follows the sequence a few times a second; <see langword="true"/> when anything changed.</summary>
    private bool TickSequence(DateTimeOffset now)
    {
        if (_pending is { } pending && now >= pending.At)
        {
            _pending = null;
            if (TryGetCues(out var evt, out var cues) && _cursor.Resolve(cues) is var index && index < cues.Count
                && cues[index].Item == pending.Item && cues[index].TrackIndex == pending.TrackIndex)
            {
                StartCue(evt, cues, index, TimeSpan.Zero);
            }

            return true;
        }

        if (_now is not { } playing)
        {
            return false;
        }

        var program = playing.Source == PlaybackSource.Program ? FindPlayingCue(playing) : null;
        var position = playing.Clip.Position;
        if (program is { } p)
        {
            FireCuePoints(p.Cues[p.Index], position);
        }

        if (playing.Clip.HasEnded || position >= playing.End)
        {
            StopCurrent(TimeSpan.Zero);
            if (program is { } ended)
            {
                Ended(ended.Evt, ended.Cues, ended.Index);
            }

            return true;
        }

        return program is { } running && Transition(running.Evt, running.Cues, running.Index, playing, position);
    }

    /// <summary>A program track ended: the next track of a sequence follows, after its pause.</summary>
    private void Ended(CompetitionEvent evt, IReadOnlyList<Cue> cues, int index)
    {
        var cue = cues[index];
        Emit(ShowSignalKind.TrackEnded, cue.Item, cue.Entry, cue.Track);
        if (NextInSequence(cues, index) is not { } next)
        {
            if (index + 1 >= cues.Count || cues[index + 1].Item != cue.Item)
            {
                Emit(ShowSignalKind.EntryEnded, cue.Item, cue.Entry, null);
            }

            return;
        }

        var transition = cue.Entry!.Sequence!.TransitionInto(cues[next].Track!.Id);
        if (transition.Hold)
        {
            // Armed with no time: the tick never starts it; GO does, as GO during a wait.
            _pending = new PendingCue(cues[next].Item, cues[next].TrackIndex, DateTimeOffset.MaxValue);
            Emit(ShowSignalKind.HoldStarted, cues[next].Item, cues[next].Entry, cues[next].Track);
            return;
        }

        var pause = transition.Crossfade ? TimeSpan.Zero : transition.Duration;
        if (pause <= TimeSpan.Zero)
        {
            StartCue(evt, cues, next, TimeSpan.Zero);
            return;
        }

        _pending = new PendingCue(cues[next].Item, cues[next].TrackIndex, _clock.GetUtcNow() + pause);
        Emit(ShowSignalKind.WaitStarted, cues[next].Item, cues[next].Entry, cues[next].Track, duration: pause);
    }

    /// <summary>Starts a crossfade into the next track, or the end fade of the last one, when its time has come.</summary>
    private bool Transition(CompetitionEvent evt, IReadOnlyList<Cue> cues, int index, NowPlaying playing, TimeSpan position)
    {
        var cue = cues[index];
        if (cue.Entry?.Sequence is not { } sequence)
        {
            return false;
        }

        var left = playing.End - position;
        if (NextInSequence(cues, index) is { } next)
        {
            var transition = sequence.TransitionInto(cues[next].Track!.Id);
            if (!transition.Crossfade || left > transition.Duration)
            {
                return false;
            }

            Emit(ShowSignalKind.FadeStarted, cue.Item, cue.Entry, cue.Track, duration: left);
            StartCue(evt, cues, next, left);
            return true;
        }

        var isLast = index + 1 >= cues.Count || cues[index + 1].Item != cue.Item;
        if (!isLast || _endFadeStarted || sequence.FadeOut is not { } fade || left > fade)
        {
            return false;
        }

        _endFadeStarted = true;
        Fade(playing.Clip, 1f, 0f, left, sequence.Curve);
        Emit(ShowSignalKind.FadeStarted, cue.Item, cue.Entry, cue.Track, duration: left);
        return true;
    }

    /// <summary>The cue GO plays next, when it is the following track of the same sequence.</summary>
    private int? NextInSequence(IReadOnlyList<Cue> cues, int index)
    {
        var next = _cursor.Resolve(cues);
        return cues[index].Entry?.Sequence is not null && next < cues.Count && cues[next].Item == cues[index].Item
               && cues[next].Track is not null && next > index
            ? next
            : null;
    }

    private void FireCuePoints(Cue cue, TimeSpan position)
    {
        if (cue.Entry?.Sequence is not { } sequence || cue.Track is not { } track)
        {
            return;
        }

        foreach (var point in sequence.CuePointsOf(track.Id).Where(c => c.At <= position && c.At >= track.Start))
        {
            if (_firedCuePoints.Add(point.Id))
            {
                Emit(ShowSignalKind.CuePoint, cue.Item, cue.Entry, track, point.Name, point: point);
            }
        }
    }

    /// <summary>
    /// After a jump in a sequence's track: cue points before the new position
    /// count as fired (a jump forward must not fire them all at once), those
    /// after it fire again, and an end fade jumped back from starts over.
    /// </summary>
    private void AfterSeek(NowPlaying playing, TimeSpan position)
    {
        if (FindPlayingCue(playing) is not { } found || found.Cues[found.Index] is not { Entry.Sequence: { } sequence, Track: { } track })
        {
            return;
        }

        foreach (var point in sequence.CuePointsOf(track.Id))
        {
            _ = point.At <= position ? _firedCuePoints.Add(point.Id) : _firedCuePoints.Remove(point.Id);
        }

        if (_endFadeStarted)
        {
            // Back to full level; the next tick fades again if the new position is inside the fade.
            _endFadeStarted = false;
            DropCurves(playing.Clip);
            playing.Clip.FadeFrom(1f, 1f, TimeSpan.FromMilliseconds(1));
        }
    }

    private (CompetitionEvent Evt, IReadOnlyList<Cue> Cues, int Index)? FindPlayingCue(NowPlaying playing)
    {
        if (_session.Current is null || !TryGetCues(out var evt, out var cues))
        {
            return null;
        }

        for (var i = 0; i < cues.Count; i++)
        {
            if (cues[i].Item == _currentItem && cues[i].Track?.Id == playing.Track)
            {
                return (evt, cues, i);
            }
        }

        return null;
    }

    /// <summary>A cue waiting to start: after an entry's start delay or a pause between tracks.</summary>
    private sealed record PendingCue(ProgramItemId Item, int TrackIndex, DateTimeOffset At);
}

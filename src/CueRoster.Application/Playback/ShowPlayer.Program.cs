using CueRoster.Domain;

namespace CueRoster.Application.Playback;

// The program cursor: GO, back, skip and jumping to a line.
public sealed partial class ShowPlayer
{
    /// <summary>
    /// Starts the next cue of the program and moves the cursor past it. What
    /// was playing stops. A break or an entry without music is passed with
    /// no sound, so the operator can play a favorite.
    /// </summary>
    /// <returns><see langword="false"/> when the program has ended or the event has no zones.</returns>
    /// <exception cref="AudioException">The music cannot be played; the cursor stays on the cue.</exception>
    public bool Go()
    {
        lock (_gate)
        {
            if (!TryGetCues(out var evt, out var cues))
            {
                return false;
            }

            var index = _cursor.Resolve(cues);
            if (index >= cues.Count)
            {
                return false;
            }

            var cue = cues[index];
            StopCurrent(TimeSpan.Zero);
            if (cue is { Entry: { } entry, Track: { } track })
            {
                // Start before moving the cursor: if the file is missing, GO
                // can be pressed again after the problem is fixed.
                StartTrack(evt, entry, track, PlaybackSource.Program);
            }

            // The line started when its first track did: the second track of
            // the same entry does not restart its clock (the schedule uses it).
            if (cue.Item != _currentItem)
            {
                _currentStartedAt = _clock.GetLocalNow();
            }

            _currentItem = cue.Item;
            _cursor = CueCursor.AfterPlayed(cues, index);
            PreloadCue(cues, index + 1);
        }

        RaiseStateChanged();
        return true;
    }

    /// <summary>Moves the cursor one cue back, without changing what plays.</summary>
    public void StepBack() => MoveCursor(-1);

    /// <summary>Moves the cursor one cue forward (skips a cue), without changing what plays.</summary>
    public void StepForward() => MoveCursor(+1);

    /// <summary>Makes a track of <paramref name="item"/> (its first, unless told) the cue GO starts next.</summary>
    /// <param name="item">A line of the played zone's program.</param>
    /// <param name="trackIndex">Which of its tracks; the first when it has no such track.</param>
    /// <returns><see langword="false"/> when the line is not in that program.</returns>
    public bool CueItem(ProgramItemId item, int trackIndex = 0)
    {
        lock (_gate)
        {
            if (!TryGetCues(out _, out var cues))
            {
                return false;
            }

            var index = -1;
            for (var i = 0; i < cues.Count && index < 0; i++)
            {
                index = cues[i].Item == item ? i : -1;
            }

            if (index < 0)
            {
                return false;
            }

            for (var i = index; i < cues.Count && cues[i].Item == item; i++)
            {
                index = cues[i].TrackIndex == trackIndex ? i : index;
            }

            _cursor = CueCursor.At(cues, index);
            PreloadCue(cues, index);
        }

        RaiseStateChanged();
        return true;
    }

    private void MoveCursor(int delta)
    {
        lock (_gate)
        {
            if (!TryGetCues(out _, out var cues))
            {
                return;
            }

            var index = Math.Clamp(_cursor.Resolve(cues) + delta, 0, cues.Count);
            _cursor = CueCursor.At(cues, index);
            PreloadCue(cues, index);
        }

        RaiseStateChanged();
    }

    /// <summary>Builds the cues of the played zone; <see langword="false"/> when there is no zone.</summary>
    private bool TryGetCues(out CompetitionEvent evt, out IReadOnlyList<Cue> cues)
    {
        evt = _session.RequireCurrent();
        _event = evt;
        if (EffectiveZone(evt) is { } zone)
        {
            cues = Cue.Build(evt, zone);
            return true;
        }

        cues = [];
        return false;
    }

    /// <summary>
    /// Loads the music of the cue at <paramref name="index"/> ahead of time, so
    /// GO starts it without waiting for the disk.
    /// </summary>
    private void PreloadCue(IReadOnlyList<Cue> cues, int index)
    {
        DropPreload();
        if (index >= cues.Count || cues[index].Track is not { } track)
        {
            return;
        }

        try
        {
            _preload = (track.Id, Load(track.Asset));
        }
        catch (AudioException)
        {
            // Missing or damaged music is reported when GO reaches the cue;
            // preloading is only an optimisation.
        }
    }
}

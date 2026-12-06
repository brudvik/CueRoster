using CueRoster.Domain;

namespace CueRoster.Application.Playback;

// The status snapshot the UI polls.
public sealed partial class ShowPlayer
{
    /// <summary>Gets what plays and what GO starts next.</summary>
    /// <returns>The current status.</returns>
    public PlaybackStatus GetStatus()
    {
        lock (_gate)
        {
            var evt = _session.Current;
            var zone = evt is null ? null : EffectiveZone(evt);
            ProgramItemId? nextItem = null;
            var nextTrack = 0;
            if (evt is not null && zone is { } z)
            {
                var cues = Cue.Build(evt, z);
                var index = _cursor.Resolve(cues);
                if (index < cues.Count)
                {
                    (nextItem, nextTrack) = (cues[index].Item, cues[index].TrackIndex);
                }
            }

            if (_now is not { } p)
            {
                return PlaybackStatus.Idle(zone, _currentItem, nextItem, nextTrack)
                    with
                    {
                        Output = CurrentOutputState, OutputName = _deviceName, CurrentStartedAt = _currentStartedAt,
                        Waiting = Waiting(evt, zone), InSequence = InSequence(evt, zone),
                    };
            }

            var length = p.End - p.Start;
            var elapsed = TimeSpan.FromTicks(Math.Clamp((p.Clip.Position - p.Start).Ticks, 0, length.Ticks));
            var state = p.Clip.IsPlaying ? PlaybackState.Playing : PlaybackState.Paused;
            return new PlaybackStatus(state, p.Source, p.Title, p.Detail, p.Entry, p.Track, p.Favorite,
                _currentItem, elapsed, length, p.EntryOffset + elapsed, p.MaxDuration, nextItem, nextTrack, zone,
                CurrentOutputState, _deviceName, _currentStartedAt)
            {
                Media = new PlayingMedia(p.Asset.ContentHash, p.Start, p.Asset.Duration),
                Waiting = Waiting(evt, zone),
                InSequence = InSequence(evt, zone),
                Ahead = Ahead(evt, zone, p, length - elapsed),
            };
        }
    }

    /// <summary>The cue waiting to start (after a start delay or a pause), with the time left.</summary>
    private PendingStart? Waiting(CompetitionEvent? evt, ZoneId? zone)
    {
        if (_pending is not { } pending || evt is null || zone is not { } z)
        {
            return null;
        }

        var cue = Cue.Build(evt, z).FirstOrDefault(c => c.Item == pending.Item && c.TrackIndex == pending.TrackIndex);
        var isHold = pending.At == DateTimeOffset.MaxValue;
        var left = isHold ? TimeSpan.Zero : pending.At - _clock.GetUtcNow();
        return cue?.Track is null ? null : new PendingStart(
            left > TimeSpan.Zero ? left : TimeSpan.Zero,
            evt.GetTeam(cue.Entry!.TeamId).Name,
            cue.Track.Title,
            cue.TrackIndex == 0,
            isHold);
    }

    /// <summary>Whether the line on the floor is an entry with a sequence.</summary>
    private bool InSequence(CompetitionEvent? evt, ZoneId? zone) =>
        evt is not null && zone is { } z && _currentItem is { } item
        && Cue.Build(evt, z).FirstOrDefault(c => c.Item == item)?.Entry?.Sequence is not null;
}

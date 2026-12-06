using CueRoster.Domain;
using CueRoster.Domain.Music;
using CueRoster.Domain.Teams;

namespace CueRoster.Application.Playback;

// Playing, pausing, fading, end points and the status snapshot.
public sealed partial class ShowPlayer
{
    /// <summary>How long a playing track fades when a favorite replaces it.</summary>
    public static readonly TimeSpan FavoriteCrossFade = TimeSpan.FromSeconds(1);

    private readonly List<(IAudioClip Clip, DateTimeOffset Until)> _fading = [];
    private NowPlaying? _now;
    private (TrackId Track, IAudioClip Clip)? _preload;

    /// <summary>Plays one track of an entry by hand; the program cursor does not move.</summary>
    /// <param name="entryId">The entry.</param>
    /// <param name="trackId">The track.</param>
    public void PlayTrack(EntryId entryId, TrackId trackId)
    {
        lock (_gate)
        {
            var evt = _session.RequireCurrent();
            var entry = evt.GetEntry(entryId);
            var track = entry.FindTrack(trackId)
                ?? throw new DomainException(DomainErrorCode.NotFound, $"Track {trackId} was not found.");
            StopCurrent(TimeSpan.Zero);
            StartTrack(evt, entry, track, PlaybackSource.SingleTrack);
        }

        RaiseStateChanged();
    }

    /// <summary>Plays a favorite of the event; a playing track fades out. The program cursor does not move.</summary>
    /// <param name="favoriteId">The event favorite.</param>
    public void PlayFavorite(FavoriteId favoriteId)
    {
        Favorite favorite;
        lock (_gate)
        {
            favorite = _session.RequireCurrent().Favorites.FirstOrDefault(f => f.Id == favoriteId)
                ?? throw new DomainException(DomainErrorCode.NotFound, $"Favorite {favoriteId} was not found.");
        }

        PlayFavorite(favorite.Id, favorite.Title, favorite.Asset);
    }

    /// <summary>
    /// Plays any favorite music, such as a favorite stored on this computer;
    /// a playing track fades out. The program cursor does not move.
    /// </summary>
    /// <param name="id">The favorite's identity, shown in the status.</param>
    /// <param name="title">The title shown.</param>
    /// <param name="asset">The music.</param>
    public void PlayFavorite(FavoriteId id, string title, AudioAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);
        lock (_gate)
        {
            var clip = Load(asset);
            StopCurrent(FavoriteCrossFade);
            clip.SetVolume(VolumeFor(asset));
            clip.Play();
            _now = new NowPlaying(clip, PlaybackSource.Favorite, title, null, null, null, id,
                TimeSpan.Zero, asset.Duration, TimeSpan.Zero, null, asset, _clock.GetLocalNow());
        }

        RaiseStateChanged();
    }

    /// <summary>Pauses what plays, or resumes it when paused.</summary>
    public void TogglePause()
    {
        lock (_gate)
        {
            if (_now is null)
            {
                return;
            }

            if (_now.Clip.IsPlaying)
            {
                _now.Clip.Pause();
            }
            else
            {
                _now.Clip.Play();
            }
        }

        RaiseStateChanged();
    }

    /// <summary>Stops what plays, at once or with a fade-out.</summary>
    /// <param name="fade">How long the fade takes; zero stops at once.</param>
    public void Stop(TimeSpan fade)
    {
        lock (_gate)
        {
            StopCurrent(fade);
        }

        RaiseStateChanged();
    }

    /// <summary>
    /// Housekeeping, called a few times a second by <see cref="PlaybackTicker"/>:
    /// stops a track at its end point, releases finished fades and watches
    /// the sound device.
    /// </summary>
    public void Tick()
    {
        var changed = false;
        lock (_gate)
        {
            var now = _clock.GetUtcNow();
            if (_disposed)
            {
                return;
            }

            changed = CheckOutput(now);
            foreach (var done in _fading.Where(f => f.Until <= now).ToList())
            {
                done.Clip.Dispose();
                _fading.Remove(done);
            }

            if (_now is { } playing && (playing.Clip.HasEnded || playing.Clip.Position >= playing.End))
            {
                StopCurrent(TimeSpan.Zero);
                changed = true;
            }
        }

        if (changed)
        {
            RaiseStateChanged();
        }
    }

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
                    with { Output = CurrentOutputState, OutputName = _deviceName, CurrentStartedAt = _currentStartedAt };
            }

            var length = p.End - p.Start;
            var elapsed = TimeSpan.FromTicks(Math.Clamp((p.Clip.Position - p.Start).Ticks, 0, length.Ticks));
            var state = p.Clip.IsPlaying ? PlaybackState.Playing : PlaybackState.Paused;
            return new PlaybackStatus(state, p.Source, p.Title, p.Detail, p.Entry, p.Track, p.Favorite,
                _currentItem, elapsed, length, p.EntryOffset + elapsed, p.MaxDuration, nextItem, nextTrack, zone,
                CurrentOutputState, _deviceName, _currentStartedAt)
            {
                Media = new PlayingMedia(p.Asset.ContentHash, p.Start, p.Asset.Duration),
            };
        }
    }

    private void StartTrack(CompetitionEvent evt, Entry entry, Track track, PlaybackSource source)
    {
        var clip = TakePreload(track.Id) ?? Load(track.Asset);
        clip.SetVolume(VolumeFor(track.Asset));
        clip.Seek(track.Start);
        clip.Play();

        // Time used by the entry's earlier tracks, for the max-time meter.
        var offset = entry.Tracks.TakeWhile(t => t.Id != track.Id)
            .Aggregate(TimeSpan.Zero, (sum, t) => sum + t.EffectiveDuration);
        var detail = entry.Tracks.Count > 1 ? $"{entry.Title} · {track.Title}" : entry.Title;
        _now = new NowPlaying(clip, source, evt.GetTeam(entry.TeamId).Name, detail, entry.Id, track.Id, null,
            track.Start, track.End ?? track.Asset.Duration, offset, entry.MaxDuration, track.Asset, _clock.GetLocalNow());
    }

    /// <summary>
    /// The volume that plays <paramref name="asset"/> at the common loudness,
    /// or unchanged when it is not measured or normalising is turned off.
    /// Fades work on top of this (miniaudio keeps volume and fade apart).
    /// </summary>
    private float VolumeFor(AudioAsset asset) =>
        NormalizeLoudness && asset.Loudness is { } loudness ? (float)loudness.Gain() : 1f;

    private IAudioClip Load(AudioAsset asset)
    {
        var path = _media.FindPath(asset.ContentHash)
            ?? throw new AudioException($"The music file '{asset.FileName}' is missing on this computer.");
        return Output().Load(path);
    }

    private void StopCurrent(TimeSpan fade)
    {
        if (_now is not { } playing)
        {
            return;
        }

        _now = null;
        RecordPlayed(playing);
        if (fade <= TimeSpan.Zero || !playing.Clip.IsPlaying)
        {
            playing.Clip.Dispose();
            return;
        }

        // The clip keeps playing while it fades; Tick releases it afterwards.
        playing.Clip.FadeTo(0f, fade);
        _fading.Add((playing.Clip, _clock.GetUtcNow() + fade));
    }

    private void StopAll()
    {
        StopCurrent(TimeSpan.Zero);
        _fading.ForEach(f => f.Clip.Dispose());
        _fading.Clear();
        DropPreload();
    }

    private IAudioClip? TakePreload(TrackId track)
    {
        if (_preload is { } preload && preload.Track == track)
        {
            _preload = null;
            return preload.Clip;
        }

        DropPreload();
        return null;
    }

    private void DropPreload()
    {
        _preload?.Clip.Dispose();
        _preload = null;
    }

    /// <summary>What plays now, with the facts the status needs.</summary>
    private sealed record NowPlaying(
        IAudioClip Clip, PlaybackSource Source, string Title, string? Detail,
        EntryId? Entry, TrackId? Track, FavoriteId? Favorite,
        TimeSpan Start, TimeSpan End, TimeSpan EntryOffset, TimeSpan? MaxDuration, AudioAsset Asset, DateTimeOffset StartedAt);
}

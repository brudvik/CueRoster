using CueRoster.Domain;

namespace CueRoster.Application.Playback;

// What was actually played: every track of an entry that stopped, with when
// it started and how long it played, for the time report after the show.
public sealed partial class ShowPlayer
{
    private readonly List<PlayedTrack> _played = [];

    /// <summary>
    /// Takes the tracks that finished since the last call. The caller writes
    /// them to the change log on the UI thread: the player's ticker thread
    /// must never change the event while the screen reads it.
    /// </summary>
    /// <returns>The finished tracks, oldest first, of the event that is open now.</returns>
    public IReadOnlyList<PlayedTrack> TakePlayed()
    {
        lock (_gate)
        {
            var played = _played.Where(p => ReferenceEquals(p.Event, _session.Current)).ToList();
            _played.Clear();
            return played;
        }
    }

    /// <summary>Notes a track of an entry that stops now (favorites are not timed).</summary>
    private void RecordPlayed(NowPlaying playing)
    {
        if (playing is not { Entry: { } entry, Track: { } track } || _session.Current is not { } evt)
        {
            return;
        }

        var length = playing.End - playing.Start;
        TimeSpan position;
        try
        {
            position = playing.Clip.Position;
        }
        catch (AudioException)
        {
            position = playing.Start;   // the device is gone; the time cannot be read
        }

        var played = TimeSpan.FromTicks(Math.Clamp((position - playing.Start).Ticks, 0, length.Ticks));
        var item = playing.Source == PlaybackSource.Program ? _currentItem : null;
        _played.Add(new PlayedTrack(evt, item, entry, track, playing.StartedAt, played, playing.MaxDuration));
    }
}

/// <summary>A track of an entry that has finished playing.</summary>
/// <param name="Event">The event it belongs to.</param>
/// <param name="Item">The program line GO started, or <see langword="null"/> when played by hand.</param>
/// <param name="Entry">The entry.</param>
/// <param name="Track">The track.</param>
/// <param name="StartedAt">When it started (local time).</param>
/// <param name="Played">How long it played, from its start point.</param>
/// <param name="MaxDuration">The entry's maximum time, if any.</param>
public sealed record PlayedTrack(
    CompetitionEvent Event, ProgramItemId? Item, EntryId Entry, TrackId Track, DateTimeOffset StartedAt, TimeSpan Played, TimeSpan? MaxDuration);

using CueRoster.Domain;

namespace CueRoster.Application.Playback;

/// <summary>Whether sound is coming out.</summary>
public enum PlaybackState
{
    /// <summary>Nothing is loaded or playing.</summary>
    Idle,

    /// <summary>A track is playing.</summary>
    Playing,

    /// <summary>A track is paused and can be resumed.</summary>
    Paused,
}

/// <summary>Whether the chosen sound device can be heard.</summary>
public enum OutputState
{
    /// <summary>The chosen device is connected (or will be opened when needed).</summary>
    Ready,

    /// <summary>The chosen device is missing, for example unplugged; nothing can play.</summary>
    Lost,

    /// <summary>The chosen device is missing and the system default plays instead, at the operator's choice.</summary>
    Fallback,
}

/// <summary>Why the current track is playing.</summary>
public enum PlaybackSource
{
    /// <summary>Started by GO from the zone's program.</summary>
    Program,

    /// <summary>A single track started by hand, outside the program order.</summary>
    SingleTrack,

    /// <summary>A favorite, for example break music.</summary>
    Favorite,
}

/// <summary>
/// A snapshot of the player for the screen: what plays, how far it has come,
/// and what GO will start next. Read it with <see cref="Queries.GetPlaybackStatus"/>.
/// </summary>
/// <param name="State">Playing, paused or idle.</param>
/// <param name="Source">Why the track plays, or <see langword="null"/> when idle.</param>
/// <param name="Title">The team (program and single tracks) or favorite title.</param>
/// <param name="Detail">Entry and track title, for tracks of an entry.</param>
/// <param name="Entry">The entry playing, if any.</param>
/// <param name="Track">The track playing, if any.</param>
/// <param name="Favorite">The favorite playing, if any.</param>
/// <param name="CurrentItem">The program line last started by GO.</param>
/// <param name="Elapsed">Time played of the current track, from its start point.</param>
/// <param name="Length">The current track's playing time between its start and end points.</param>
/// <param name="EntryElapsed">Time used by the entry: earlier tracks plus <paramref name="Elapsed"/>.</param>
/// <param name="MaxDuration">The entry's maximum time, if it has one.</param>
/// <param name="NextItem">The program line GO starts next, or <see langword="null"/> at the end.</param>
/// <param name="NextTrackIndex">The track of <paramref name="NextItem"/> GO starts next.</param>
/// <param name="Zone">The zone whose program GO plays.</param>
/// <param name="Output">Whether the chosen sound device can be heard.</param>
/// <param name="OutputName">The chosen device's name, or <see langword="null"/> for the system default.</param>
/// <param name="CurrentStartedAt">When <paramref name="CurrentItem"/> was started by GO (local time).</param>
public sealed record PlaybackStatus(
    PlaybackState State,
    PlaybackSource? Source,
    string? Title,
    string? Detail,
    EntryId? Entry,
    TrackId? Track,
    FavoriteId? Favorite,
    ProgramItemId? CurrentItem,
    TimeSpan Elapsed,
    TimeSpan Length,
    TimeSpan EntryElapsed,
    TimeSpan? MaxDuration,
    ProgramItemId? NextItem,
    int NextTrackIndex,
    ZoneId? Zone,
    OutputState Output = OutputState.Ready,
    string? OutputName = null,
    DateTimeOffset? CurrentStartedAt = null)
{
    /// <summary>Gets the file that plays and where in it, for drawing its waveform; <see langword="null"/> when idle.</summary>
    public PlayingMedia? Media { get; init; }

    /// <summary>
    /// Gets the track of a sequence that is waiting to start (after GO's start
    /// delay, or in a pause between tracks), or <see langword="null"/>.
    /// </summary>
    public PendingStart? Waiting { get; init; }

    /// <summary>Gets whether the line on the floor is an entry whose tracks run as a sequence.</summary>
    public bool InSequence { get; init; }

    /// <summary>Gets a stop of the sequence coming up soon (one waiting for GO, or the end), or <see langword="null"/>.</summary>
    public StopAhead? Ahead { get; init; }

    /// <summary>Time left of the current track.</summary>
    public TimeSpan Remaining => Length > Elapsed ? Length - Elapsed : TimeSpan.Zero;

    /// <summary>Whether the entry has used more than its maximum time.</summary>
    public bool IsOverMaxDuration => MaxDuration is { } max && EntryElapsed > max;

    /// <summary>The status when nothing plays.</summary>
    /// <param name="zone">The zone GO plays.</param>
    /// <param name="currentItem">The line last started.</param>
    /// <param name="nextItem">The line GO starts next.</param>
    /// <param name="nextTrack">The track GO starts next.</param>
    /// <returns>An idle status.</returns>
    public static PlaybackStatus Idle(ZoneId? zone, ProgramItemId? currentItem, ProgramItemId? nextItem, int nextTrack) =>
        new(PlaybackState.Idle, null, null, null, null, null, null, currentItem,
            TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero, null, nextItem, nextTrack, zone);
}

/// <summary>The music file that plays, and the part of it that is played.</summary>
/// <param name="ContentHash">The file in the media store.</param>
/// <param name="Start">Where the track starts in the file (its start point).</param>
/// <param name="FileLength">The length of the whole file.</param>
public sealed record PlayingMedia(string ContentHash, TimeSpan Start, TimeSpan FileLength);

/// <summary>A sequence's track waiting to start.</summary>
/// <param name="Left">The time until it starts.</param>
/// <param name="Team">The team.</param>
/// <param name="Track">The track's title.</param>
/// <param name="IsFirst">Whether it is the entry's first track (the wait after GO) rather than a pause between tracks.</param>
/// <param name="IsHold">Whether the sequence stopped and waits for GO, with no time (<paramref name="Left"/> is zero).</param>
public sealed record PendingStart(TimeSpan Left, string Team, string Track, bool IsFirst, bool IsHold = false);

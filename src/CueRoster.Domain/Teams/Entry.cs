namespace CueRoster.Domain.Teams;

/// <summary>
/// One performance by a team, in a category, with one or more music
/// <see cref="Track"/>s played in order (for example entrance, routine, exit).
/// </summary>
/// <remarks>
/// A maximum time is often, but not always, given per entry. When it is set,
/// the total of the tracks is checked against it before the event, and the
/// elapsed time is compared with it live during the performance.
/// </remarks>
public sealed class Entry
{
    private readonly List<Track> _tracks = [];

    /// <summary>Creates an entry. Only the event adds entries.</summary>
    internal Entry(EntryId id, TeamId teamId, string title, string? category, TimeSpan? maxDuration)
    {
        Id = id;
        TeamId = teamId;
        Title = title;
        Category = category;
        MaxDuration = maxDuration;
    }

    /// <summary>Gets the identifier.</summary>
    public EntryId Id { get; }

    /// <summary>Gets the team that performs this entry.</summary>
    public TeamId TeamId { get; }

    /// <summary>Gets the title, for example "Squad routine".</summary>
    public string Title { get; internal set; }

    /// <summary>Gets the category or class, for example "Squad junior"; optional.</summary>
    public string? Category { get; internal set; }

    /// <summary>Gets the maximum allowed time, or <see langword="null"/> when none is given.</summary>
    public TimeSpan? MaxDuration { get; internal set; }

    /// <summary>Gets what the speaker says when the entry is announced, or <see langword="null"/> when nothing is written.</summary>
    public string? Announcement { get; internal set; }

    /// <summary>
    /// Gets how the tracks run on their own after GO (waits, transitions, fade
    /// and cue points), or <see langword="null"/> when each track needs its own GO.
    /// </summary>
    public EntrySequence? Sequence { get; internal set; }

    /// <summary>Gets the tracks in playing order.</summary>
    public IReadOnlyList<Track> Tracks => _tracks.AsReadOnly();

    /// <summary>Gets the total playing time of all tracks, after trimming.</summary>
    public TimeSpan TotalDuration => _tracks.Aggregate(TimeSpan.Zero, (sum, track) => sum + track.EffectiveDuration);

    /// <summary>Gets how much the tracks exceed the maximum time, or <see langword="null"/> when within it or no maximum is set.</summary>
    public TimeSpan? Overrun =>
        MaxDuration is { } max && TotalDuration > max ? TotalDuration - max : null;

    /// <summary>Gets whether the tracks together are longer than the maximum time.</summary>
    public bool IsOverMaxDuration => Overrun is not null;

    /// <summary>Finds one of this entry's tracks.</summary>
    /// <param name="trackId">The track to look for.</param>
    /// <returns>The track, or <see langword="null"/> if the entry does not have it.</returns>
    public Track? FindTrack(TrackId trackId) => _tracks.Find(track => track.Id == trackId);

    /// <summary>Inserts a track, or appends it when <paramref name="index"/> is <see langword="null"/>.</summary>
    internal void AddTrack(Track track, int? index) => _tracks.InsertOrAdd(track, index);

    /// <summary>Removes a track.</summary>
    internal void RemoveTrack(Track track) => _tracks.Remove(track);

    /// <summary>Moves a track to a new position in the playing order.</summary>
    internal bool MoveTrack(TrackId trackId, int newIndex) => _tracks.Move(track => track.Id == trackId, newIndex);
}

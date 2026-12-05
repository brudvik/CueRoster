using CueRoster.Domain.Music;
using CueRoster.Domain.Teams;

namespace CueRoster.Domain;

// Teams, their entries and the entries' tracks. Removing a team or an entry
// also removes it from any run order, so the program never points at
// something that no longer exists.
public sealed partial class CompetitionEvent
{
    /// <summary>Registers a team.</summary>
    /// <param name="name">The team name; unique within the event.</param>
    /// <param name="club">The club or organisation, if different from the name.</param>
    /// <returns>The identifier of the new team.</returns>
    /// <exception cref="DomainException">The name is invalid or already used.</exception>
    public TeamId RegisterTeam(string name, string? club = null)
    {
        var clean = Guard.Name(name, "Team");
        Guard.UniqueName(_teams.Select(team => team.Name), clean, "Team");

        var team = new Team(TeamId.New(), clean, Guard.OptionalName(club, "Club"));
        _teams.Add(team);
        return team.Id;
    }

    /// <summary>Changes a team's name and club.</summary>
    /// <param name="teamId">The team to change.</param>
    /// <param name="name">The new name; unique within the event.</param>
    /// <param name="club">The new club, or <see langword="null"/> for none.</param>
    /// <exception cref="DomainException">The team does not exist, or the name is invalid or already used.</exception>
    public void UpdateTeam(TeamId teamId, string name, string? club)
    {
        var team = GetTeam(teamId);
        var clean = Guard.Name(name, "Team");
        Guard.UniqueName(_teams.Where(other => other != team).Select(other => other.Name), clean, "Team");
        var cleanClub = Guard.OptionalName(club, "Club");

        team.Name = clean;
        team.Club = cleanClub;
    }

    /// <summary>Removes a team and all its entries, also from every run order.</summary>
    /// <param name="teamId">The team to remove.</param>
    /// <exception cref="DomainException">The team does not exist.</exception>
    public void RemoveTeam(TeamId teamId)
    {
        var team = GetTeam(teamId);
        foreach (var entry in team.Entries)
        {
            Unschedule(entry.Id);
        }

        _teams.Remove(team);
    }

    /// <summary>Adds an entry (a performance) to a team.</summary>
    /// <param name="teamId">The team that performs.</param>
    /// <param name="title">The entry title.</param>
    /// <param name="category">The category or class, if any.</param>
    /// <param name="maxDuration">The maximum allowed time, if one is given.</param>
    /// <returns>The identifier of the new entry.</returns>
    /// <exception cref="DomainException">The team does not exist, or a value is invalid.</exception>
    public EntryId AddEntry(TeamId teamId, string title, string? category = null, TimeSpan? maxDuration = null)
    {
        var team = GetTeam(teamId);
        var entry = new Entry(
            EntryId.New(),
            team.Id,
            Guard.Name(title, "Entry"),
            Guard.OptionalName(category, "Category"),
            ValidMaxDuration(maxDuration));
        team.AddEntry(entry);
        return entry.Id;
    }

    /// <summary>Changes an entry's title, category and maximum time.</summary>
    /// <param name="entryId">The entry to change.</param>
    /// <param name="title">The new title.</param>
    /// <param name="category">The new category, or <see langword="null"/> for none.</param>
    /// <param name="maxDuration">The new maximum time, or <see langword="null"/> for none.</param>
    /// <exception cref="DomainException">The entry does not exist, or a value is invalid.</exception>
    public void UpdateEntry(EntryId entryId, string title, string? category, TimeSpan? maxDuration)
    {
        var entry = GetEntry(entryId);
        var cleanTitle = Guard.Name(title, "Entry");
        var cleanCategory = Guard.OptionalName(category, "Category");
        var cleanMax = ValidMaxDuration(maxDuration);

        entry.Title = cleanTitle;
        entry.Category = cleanCategory;
        entry.MaxDuration = cleanMax;
    }

    /// <summary>Removes an entry, also from any run order.</summary>
    /// <param name="entryId">The entry to remove.</param>
    /// <exception cref="DomainException">The entry does not exist.</exception>
    public void RemoveEntry(EntryId entryId)
    {
        var entry = GetEntry(entryId);
        Unschedule(entryId);
        GetTeam(entry.TeamId).RemoveEntry(entry);
    }

    /// <summary>Adds a music track to an entry.</summary>
    /// <param name="entryId">The entry.</param>
    /// <param name="title">The track title, for example "Entrance".</param>
    /// <param name="asset">The music file.</param>
    /// <param name="index">Where to insert it, or <see langword="null"/> to add it last.</param>
    /// <returns>The identifier of the new track.</returns>
    /// <exception cref="DomainException">The entry does not exist, or a value is invalid.</exception>
    public TrackId AttachTrack(EntryId entryId, string title, AudioAsset asset, int? index = null)
    {
        ArgumentNullException.ThrowIfNull(asset);
        var entry = GetEntry(entryId);
        var track = new Track(TrackId.New(), Guard.Name(title, "Track"), asset);
        entry.AddTrack(track, index);
        return track.Id;
    }

    /// <summary>Renames a track.</summary>
    /// <param name="entryId">The entry the track belongs to.</param>
    /// <param name="trackId">The track.</param>
    /// <param name="title">The new title.</param>
    /// <exception cref="DomainException">The entry or track does not exist, or the title is invalid.</exception>
    public void RenameTrack(EntryId entryId, TrackId trackId, string title) =>
        GetTrack(entryId, trackId).Title = Guard.Name(title, "Track");

    /// <summary>Sets where a track starts and stops playing within its file.</summary>
    /// <param name="entryId">The entry the track belongs to.</param>
    /// <param name="trackId">The track.</param>
    /// <param name="start">Where to start.</param>
    /// <param name="end">Where to stop, or <see langword="null"/> for the end of the file.</param>
    /// <exception cref="DomainException">The entry or track does not exist, or the points are invalid.</exception>
    public void TrimTrack(EntryId entryId, TrackId trackId, TimeSpan start, TimeSpan? end) =>
        GetTrack(entryId, trackId).Trim(start, end);

    /// <summary>Moves a track to a new position in its entry.</summary>
    /// <param name="entryId">The entry the track belongs to.</param>
    /// <param name="trackId">The track.</param>
    /// <param name="newIndex">The position after the move.</param>
    /// <exception cref="DomainException">The entry or track does not exist, or the position is invalid.</exception>
    public void MoveTrack(EntryId entryId, TrackId trackId, int newIndex)
    {
        if (!GetEntry(entryId).MoveTrack(trackId, newIndex))
        {
            throw Guard.NotFound("Track", trackId);
        }
    }

    /// <summary>Removes a track from an entry.</summary>
    /// <param name="entryId">The entry the track belongs to.</param>
    /// <param name="trackId">The track.</param>
    /// <exception cref="DomainException">The entry or track does not exist.</exception>
    public void RemoveTrack(EntryId entryId, TrackId trackId) =>
        GetEntry(entryId).RemoveTrack(GetTrack(entryId, trackId));

    /// <summary>Gets a track of an entry, or throws when either is missing.</summary>
    private Track GetTrack(EntryId entryId, TrackId trackId) =>
        GetEntry(entryId).FindTrack(trackId) ?? throw Guard.NotFound("Track", trackId);

    /// <summary>A maximum time is optional, but when given it must be positive.</summary>
    private static TimeSpan? ValidMaxDuration(TimeSpan? maxDuration) =>
        maxDuration is { } value ? Guard.PositiveDuration(value, "Maximum time") : null;
}

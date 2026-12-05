namespace CueRoster.Domain.Teams;

/// <summary>
/// A registered participant: a squad, a team or an individual performer.
/// A team has one or more <see cref="Entry"/> (performances).
/// </summary>
public sealed class Team
{
    private readonly List<Entry> _entries = [];

    /// <summary>Creates a team. Only the event registers teams.</summary>
    internal Team(TeamId id, string name, string? club)
    {
        Id = id;
        Name = name;
        Club = club;
    }

    /// <summary>Gets the identifier.</summary>
    public TeamId Id { get; }

    /// <summary>Gets the display name, for example "Nordlys Drill".</summary>
    public string Name { get; internal set; }

    /// <summary>Gets the club or organisation, if different from the name.</summary>
    public string? Club { get; internal set; }

    /// <summary>Gets the team's entries in registration order.</summary>
    public IReadOnlyList<Entry> Entries => _entries.AsReadOnly();

    /// <summary>Finds one of this team's entries.</summary>
    /// <param name="entryId">The entry to look for.</param>
    /// <returns>The entry, or <see langword="null"/> if the team does not have it.</returns>
    public Entry? FindEntry(EntryId entryId) => _entries.Find(entry => entry.Id == entryId);

    /// <summary>Adds an entry at the end.</summary>
    internal void AddEntry(Entry entry) => _entries.Add(entry);

    /// <summary>Removes an entry.</summary>
    internal void RemoveEntry(Entry entry) => _entries.Remove(entry);
}

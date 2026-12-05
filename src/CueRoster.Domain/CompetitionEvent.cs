using CueRoster.Domain.Auditing;
using CueRoster.Domain.Music;
using CueRoster.Domain.Scheduling;
using CueRoster.Domain.Teams;
using CueRoster.Domain.Venues;

namespace CueRoster.Domain;

/// <summary>
/// A competition: the root of everything stored in one <c>.cueroster</c> document.
/// </summary>
/// <remarks>
/// <para>
/// This is the aggregate root. Halls, zones, teams, entries, tracks, run orders
/// and favorites are only changed through its methods. That way rules that
/// span several parts always hold: names are unique where they must be, an
/// entry is scheduled at most once, and removing a team or zone also cleans up
/// the run orders that referred to it.
/// </para>
/// <para>
/// Every method either completes fully or throws a <see cref="DomainException"/>
/// without changing anything.
/// </para>
/// <para>
/// The class is split into partial files by area: venues, teams, scheduling
/// and favorites. Called "event" in the user interface; the code says
/// competition event because <c>Event</c> is a reserved word in some .NET languages.
/// </para>
/// </remarks>
public sealed partial class CompetitionEvent
{
    private readonly List<Hall> _halls = [];
    private readonly List<Team> _teams = [];
    private readonly Dictionary<ZoneId, RunOrder> _runOrders = [];
    private readonly List<Favorite> _favorites = [];

    private CompetitionEvent(EventId id, string name, DateOnly? date)
    {
        Id = id;
        Name = name;
        Date = date;
    }

    /// <summary>Gets the identifier.</summary>
    public EventId Id { get; }

    /// <summary>Gets the name, for example "Spring Competition 2027".</summary>
    public string Name { get; private set; }

    /// <summary>Gets the (first) day of the event, if known.</summary>
    public DateOnly? Date { get; private set; }

    /// <summary>Gets the halls in display order.</summary>
    public IReadOnlyList<Hall> Halls => _halls.AsReadOnly();

    /// <summary>Gets the registered teams in registration order.</summary>
    public IReadOnlyList<Team> Teams => _teams.AsReadOnly();

    /// <summary>Gets the event favorites, shared with every zone.</summary>
    public IReadOnlyList<Favorite> Favorites => _favorites.AsReadOnly();

    /// <summary>Gets the log of every change made to the event.</summary>
    public ChangeLog ChangeLog { get; } = new();

    /// <summary>Gets every zone in every hall, in display order.</summary>
    public IEnumerable<Zone> Zones => _halls.SelectMany(hall => hall.Zones);

    /// <summary>Gets every entry of every team, in registration order.</summary>
    public IEnumerable<Entry> Entries => _teams.SelectMany(team => team.Entries);

    /// <summary>Creates a new, empty event.</summary>
    /// <param name="name">The event name.</param>
    /// <param name="date">The (first) day of the event, if known.</param>
    /// <returns>The new event.</returns>
    /// <exception cref="DomainException">The name is invalid.</exception>
    public static CompetitionEvent Create(string name, DateOnly? date = null) =>
        new(EventId.New(), Guard.Name(name, "Event"), date);

    /// <summary>Renames the event.</summary>
    /// <param name="name">The new name.</param>
    /// <exception cref="DomainException">The name is invalid.</exception>
    public void Rename(string name) => Name = Guard.Name(name, "Event");

    /// <summary>Sets or clears the date of the event.</summary>
    /// <param name="date">The new date, or <see langword="null"/> if not decided.</param>
    public void SetDate(DateOnly? date) => Date = date;

    /// <summary>Gets a hall.</summary>
    /// <param name="hallId">The hall to get.</param>
    /// <returns>The hall.</returns>
    /// <exception cref="DomainException">The hall does not exist.</exception>
    public Hall GetHall(HallId hallId) =>
        _halls.Find(hall => hall.Id == hallId) ?? throw Guard.NotFound("Hall", hallId);

    /// <summary>Gets a zone in any hall.</summary>
    /// <param name="zoneId">The zone to get.</param>
    /// <returns>The zone.</returns>
    /// <exception cref="DomainException">The zone does not exist.</exception>
    public Zone GetZone(ZoneId zoneId) =>
        Zones.FirstOrDefault(zone => zone.Id == zoneId) ?? throw Guard.NotFound("Zone", zoneId);

    /// <summary>Gets a team.</summary>
    /// <param name="teamId">The team to get.</param>
    /// <returns>The team.</returns>
    /// <exception cref="DomainException">The team does not exist.</exception>
    public Team GetTeam(TeamId teamId) =>
        _teams.Find(team => team.Id == teamId) ?? throw Guard.NotFound("Team", teamId);

    /// <summary>Gets an entry of any team.</summary>
    /// <param name="entryId">The entry to get.</param>
    /// <returns>The entry.</returns>
    /// <exception cref="DomainException">The entry does not exist.</exception>
    public Entry GetEntry(EntryId entryId) =>
        Entries.FirstOrDefault(entry => entry.Id == entryId) ?? throw Guard.NotFound("Entry", entryId);

    /// <summary>Gets the run order (program) of a zone.</summary>
    /// <param name="zoneId">The zone.</param>
    /// <returns>The zone's run order.</returns>
    /// <exception cref="DomainException">The zone does not exist.</exception>
    public RunOrder GetRunOrder(ZoneId zoneId) =>
        _runOrders.TryGetValue(zoneId, out var runOrder) ? runOrder : throw Guard.NotFound("Zone", zoneId);
}

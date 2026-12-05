namespace CueRoster.Domain.Venues;

/// <summary>
/// A building or arena used by the event. A hall is split into one or more
/// <see cref="Zone"/>s, and each zone is run from its own PC.
/// </summary>
/// <remarks>
/// Changes go through <see cref="CompetitionEvent"/>, which checks rules that
/// span several halls (such as unique names) and keeps run orders in step.
/// </remarks>
public sealed class Hall
{
    private readonly List<Zone> _zones = [];

    /// <summary>Creates a hall. Only the event creates halls.</summary>
    internal Hall(HallId id, string name)
    {
        Id = id;
        Name = name;
    }

    /// <summary>Gets the identifier.</summary>
    public HallId Id { get; }

    /// <summary>Gets the display name, for example "Hall A – Main arena".</summary>
    public string Name { get; internal set; }

    /// <summary>Gets the zones in display order.</summary>
    public IReadOnlyList<Zone> Zones => _zones.AsReadOnly();

    /// <summary>Finds a zone in this hall.</summary>
    /// <param name="zoneId">The zone to look for.</param>
    /// <returns>The zone, or <see langword="null"/> if it is not in this hall.</returns>
    public Zone? FindZone(ZoneId zoneId) => _zones.Find(zone => zone.Id == zoneId);

    /// <summary>Adds a zone at the end.</summary>
    internal void AddZone(Zone zone) => _zones.Add(zone);

    /// <summary>Removes a zone.</summary>
    internal void RemoveZone(Zone zone) => _zones.Remove(zone);
}

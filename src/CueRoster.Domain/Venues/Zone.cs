namespace CueRoster.Domain.Venues;

/// <summary>
/// A part of a <see cref="Hall"/> with its own run order and its own PC.
/// Volunteers open the event and choose the zone they are running.
/// </summary>
public sealed class Zone
{
    /// <summary>Creates a zone. Only the event creates zones.</summary>
    internal Zone(ZoneId id, HallId hallId, string name)
    {
        Id = id;
        HallId = hallId;
        Name = name;
    }

    /// <summary>Gets the identifier.</summary>
    public ZoneId Id { get; }

    /// <summary>Gets the hall this zone belongs to.</summary>
    public HallId HallId { get; }

    /// <summary>Gets the display name, for example "Zone 1".</summary>
    public string Name { get; internal set; }
}

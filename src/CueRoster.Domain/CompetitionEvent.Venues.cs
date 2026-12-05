using CueRoster.Domain.Scheduling;
using CueRoster.Domain.Venues;

namespace CueRoster.Domain;

// Halls and zones. Every zone gets its own run order when it is created, and
// loses it when it is removed.
public sealed partial class CompetitionEvent
{
    /// <summary>Adds a hall at the end of the list.</summary>
    /// <param name="name">The hall name; unique within the event.</param>
    /// <returns>The identifier of the new hall.</returns>
    /// <exception cref="DomainException">The name is invalid or already used.</exception>
    public HallId AddHall(string name)
    {
        var clean = Guard.Name(name, "Hall");
        Guard.UniqueName(_halls.Select(hall => hall.Name), clean, "Hall");

        var hall = new Hall(HallId.New(), clean);
        _halls.Add(hall);
        return hall.Id;
    }

    /// <summary>Renames a hall.</summary>
    /// <param name="hallId">The hall to rename.</param>
    /// <param name="name">The new name; unique within the event.</param>
    /// <exception cref="DomainException">The hall does not exist, or the name is invalid or already used.</exception>
    public void RenameHall(HallId hallId, string name)
    {
        var hall = GetHall(hallId);
        var clean = Guard.Name(name, "Hall");
        Guard.UniqueName(_halls.Where(other => other != hall).Select(other => other.Name), clean, "Hall");
        hall.Name = clean;
    }

    /// <summary>Removes a hall, its zones and their run orders.</summary>
    /// <param name="hallId">The hall to remove.</param>
    /// <exception cref="DomainException">The hall does not exist.</exception>
    public void RemoveHall(HallId hallId)
    {
        var hall = GetHall(hallId);
        foreach (var zone in hall.Zones)
        {
            _runOrders.Remove(zone.Id);
        }

        _halls.Remove(hall);
    }

    /// <summary>Adds a zone to a hall, with an empty run order.</summary>
    /// <param name="hallId">The hall to add the zone to.</param>
    /// <param name="name">The zone name; unique within the hall.</param>
    /// <returns>The identifier of the new zone.</returns>
    /// <exception cref="DomainException">The hall does not exist, or the name is invalid or already used.</exception>
    public ZoneId AddZone(HallId hallId, string name)
    {
        var hall = GetHall(hallId);
        var clean = Guard.Name(name, "Zone");
        Guard.UniqueName(hall.Zones.Select(zone => zone.Name), clean, "Zone");

        var zone = new Zone(ZoneId.New(), hall.Id, clean);
        hall.AddZone(zone);
        _runOrders.Add(zone.Id, new RunOrder(zone.Id));
        return zone.Id;
    }

    /// <summary>Renames a zone.</summary>
    /// <param name="zoneId">The zone to rename.</param>
    /// <param name="name">The new name; unique within its hall.</param>
    /// <exception cref="DomainException">The zone does not exist, or the name is invalid or already used.</exception>
    public void RenameZone(ZoneId zoneId, string name)
    {
        var zone = GetZone(zoneId);
        var hall = GetHall(zone.HallId);
        var clean = Guard.Name(name, "Zone");
        Guard.UniqueName(hall.Zones.Where(other => other != zone).Select(other => other.Name), clean, "Zone");
        zone.Name = clean;
    }

    /// <summary>Removes a zone and its run order. The entries stay registered and can be scheduled elsewhere.</summary>
    /// <param name="zoneId">The zone to remove.</param>
    /// <exception cref="DomainException">The zone does not exist.</exception>
    public void RemoveZone(ZoneId zoneId)
    {
        var zone = GetZone(zoneId);
        GetHall(zone.HallId).RemoveZone(zone);
        _runOrders.Remove(zoneId);
    }
}

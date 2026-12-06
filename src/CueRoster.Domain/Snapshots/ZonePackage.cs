namespace CueRoster.Domain.Snapshots;

/// <summary>
/// Cuts an event down to one zone, for a "zone package": a <c>.cueroster</c>
/// file to carry to the computer that runs that zone, with only the music it
/// needs.
/// </summary>
/// <remarks>
/// The package keeps the event's identity, so the receiving computer
/// remembers its zone for the event and the log of both files tells one
/// story. It holds the zone's hall (with only that zone), the zone's run order,
/// the teams with entries in it (with only those entries), every favorite and
/// the whole change log, so questions afterwards can be answered from either
/// file.
/// </remarks>
public static class ZonePackage
{
    /// <summary>Creates the package snapshot.</summary>
    /// <param name="snapshot">The whole event.</param>
    /// <param name="zoneId">The zone to keep.</param>
    /// <returns>The event with only that zone.</returns>
    /// <exception cref="DomainException">The zone is not in the event.</exception>
    public static EventSnapshot Create(EventSnapshot snapshot, Guid zoneId)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var hall = snapshot.Halls.FirstOrDefault(h => h.Zones.Any(z => z.Id == zoneId))
            ?? throw new DomainException(DomainErrorCode.NotFound, $"Zone {zoneId} was not found.");
        var runOrder = snapshot.RunOrders.FirstOrDefault(r => r.ZoneId == zoneId);
        var scheduled = runOrder?.Items.Select(i => i.EntryId).OfType<Guid>().ToHashSet() ?? [];

        var teams = snapshot.Teams
            .Select(t => t with { Entries = [.. t.Entries.Where(e => scheduled.Contains(e.Id))] })
            .Where(t => t.Entries.Count > 0)
            .ToList();

        return snapshot with
        {
            Halls = [hall with { Zones = [.. hall.Zones.Where(z => z.Id == zoneId)] }],
            Teams = teams,
            RunOrders = runOrder is null ? [] : [runOrder],
        };
    }
}

using CueRoster.Domain.Auditing;
using CueRoster.Domain.Music;
using CueRoster.Domain.Scheduling;
using CueRoster.Domain.Snapshots;
using CueRoster.Domain.Teams;
using CueRoster.Domain.Venues;

namespace CueRoster.Domain;

// Rebuilding an event from a snapshot (when a document is opened).
//
// A file may come from another PC, an older version or a damaged copy, so the
// same rules are checked as when the event was built by hand: names are
// validated, duplicates and dangling references are rejected, and an entry is
// scheduled at most once. A broken file fails with a DomainException instead
// of producing an inconsistent event. Identifiers are kept as stored.
public sealed partial class CompetitionEvent
{
    /// <summary>Rebuilds an event from a snapshot, checking every domain rule.</summary>
    /// <param name="snapshot">The stored data.</param>
    /// <returns>The restored event.</returns>
    /// <exception cref="DomainException">The data breaks a domain rule or uses a newer format.</exception>
    public static CompetitionEvent FromSnapshot(EventSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.FormatVersion > EventSnapshot.CurrentFormatVersion)
        {
            throw new DomainException(
                $"Event format {snapshot.FormatVersion} is newer than supported ({EventSnapshot.CurrentFormatVersion}).");
        }

        var evt = new CompetitionEvent(new EventId(snapshot.Id), Guard.Name(snapshot.Name, "Event"), snapshot.Date);
        evt.RestoreHalls(snapshot.Halls);
        evt.RestoreTeams(snapshot.Teams);
        evt.RestoreRunOrders(snapshot.RunOrders);
        evt.IsSetupLocked = snapshot.SetupLocked;

        foreach (var favorite in snapshot.Favorites)
        {
            evt._favorites.Add(new Favorite(new FavoriteId(favorite.Id), favorite.Title, ToAsset(favorite.Asset)));
        }

        foreach (var entry in snapshot.ChangeLog)
        {
            evt.ChangeLog.Append(new ChangeLogEntry(
                entry.Timestamp,
                entry.Operator,
                entry.Machine,
                entry.Zone is { } zone ? new ZoneId(zone) : null,
                entry.Action,
                entry.Details));
        }

        return evt;
    }

    private void RestoreHalls(IEnumerable<HallSnapshot> halls)
    {
        foreach (var stored in halls)
        {
            var name = Guard.Name(stored.Name, "Hall");
            Guard.UniqueName(_halls.Select(hall => hall.Name), name, "Hall");
            var hall = new Hall(new HallId(stored.Id), name);
            _halls.Add(hall);

            foreach (var storedZone in stored.Zones)
            {
                var zoneName = Guard.Name(storedZone.Name, "Zone");
                Guard.UniqueName(hall.Zones.Select(zone => zone.Name), zoneName, "Zone");
                var zone = new Zone(new ZoneId(storedZone.Id), hall.Id, zoneName);
                hall.AddZone(zone);
                _runOrders.Add(zone.Id, new RunOrder(zone.Id));
            }
        }
    }

    private void RestoreTeams(IEnumerable<TeamSnapshot> teams)
    {
        foreach (var stored in teams)
        {
            var name = Guard.Name(stored.Name, "Team");
            Guard.UniqueName(_teams.Select(team => team.Name), name, "Team");
            var team = new Team(new TeamId(stored.Id), name, Guard.OptionalName(stored.Club, "Club"));
            _teams.Add(team);

            foreach (var storedEntry in stored.Entries)
            {
                var entry = new Entry(
                    new EntryId(storedEntry.Id),
                    team.Id,
                    Guard.Name(storedEntry.Title, "Entry"),
                    Guard.OptionalName(storedEntry.Category, "Category"),
                    ValidMaxDuration(storedEntry.MaxDuration));
                team.AddEntry(entry);

                foreach (var storedTrack in storedEntry.Tracks)
                {
                    var track = new Track(
                        new TrackId(storedTrack.Id), Guard.Name(storedTrack.Title, "Track"), ToAsset(storedTrack.Asset));
                    if (storedTrack.Start != TimeSpan.Zero || storedTrack.End is not null)
                    {
                        track.Trim(storedTrack.Start, storedTrack.End);
                    }

                    entry.AddTrack(track, index: null);
                }
            }
        }
    }

    private void RestoreRunOrders(IEnumerable<RunOrderSnapshot> runOrders)
    {
        foreach (var stored in runOrders)
        {
            var zoneId = new ZoneId(stored.ZoneId);
            foreach (var item in stored.Items)
            {
                var itemId = new ProgramItemId(item.Id);
                if (item.Kind == ProgramItemKind.Entry)
                {
                    var entryId = item.EntryId is { } id
                        ? new EntryId(id)
                        : throw new DomainException("A stored entry line has no entry.");
                    GetEntry(entryId);
                    if (FindScheduledZone(entryId) is not null)
                    {
                        throw new DomainException(DomainErrorCode.AlreadyScheduled, $"Entry {entryId} is stored twice.");
                    }

                    GetRunOrder(zoneId).Insert(ProgramItem.ForEntry(itemId, entryId), index: null);
                }
                else
                {
                    GetRunOrder(zoneId).Insert(ProgramItem.ForBreak(itemId, Guard.Name(item.Label, "Break")), index: null);
                }
            }
        }
    }

    private static AudioAsset ToAsset(AudioAssetSnapshot stored) =>
        new(stored.ContentHash, stored.FileName, stored.Duration)
        {
            Loudness = stored is { Loudness: { } lufs, Peak: { } peak } ? Music.Loudness.Create(lufs, peak) : null,
        };
}

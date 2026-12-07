using CueRoster.Domain.Auditing;
using CueRoster.Domain.Branding;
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
// scheduled at most once. Missing lists, duplicate identifiers and absurd
// durations are rejected too, because the JSON reader does not enforce them.
// A broken file fails with a DomainException instead of producing an
// inconsistent event or crashing. Identifiers are kept as stored.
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
        var ids = new HashSet<Guid>();
        evt.RestoreHalls(Stored(snapshot.Halls), ids);
        evt.RestoreTeams(Stored(snapshot.Teams), ids);
        evt.RestoreRunOrders(Stored(snapshot.RunOrders), ids);
        evt.IsSetupLocked = snapshot.SetupLocked;
        if (snapshot.Branding is { } branding)
        {
            evt.Logo = branding.LogoHash is { } hash ? new EventLogo(hash, branding.LogoFileName ?? "logo", branding.LogoAccent) : null;
            evt.SetAccentColor(branding.Accent);
        }

        foreach (var favorite in Stored(snapshot.Favorites))
        {
            Unique(ids, favorite.Id);
            evt._favorites.Add(new Favorite(new FavoriteId(favorite.Id), favorite.Title, ToAsset(favorite.Asset)));
        }

        foreach (var entry in Stored(snapshot.ChangeLog))
        {
            evt.ChangeLog.Append(new ChangeLogEntry(
                entry.Timestamp,
                entry.Operator ?? string.Empty,
                entry.Machine ?? string.Empty,
                entry.Zone is { } zone ? new ZoneId(zone) : null,
                entry.Action ?? string.Empty,
                entry.Details ?? string.Empty));
        }

        return evt;
    }

    private void RestoreHalls(IEnumerable<HallSnapshot> halls, HashSet<Guid> ids)
    {
        foreach (var stored in halls)
        {
            Unique(ids, stored.Id);
            var name = Guard.Name(stored.Name, "Hall");
            Guard.UniqueName(_halls.Select(hall => hall.Name), name, "Hall");
            var hall = new Hall(new HallId(stored.Id), name);
            _halls.Add(hall);

            foreach (var storedZone in Stored(stored.Zones))
            {
                Unique(ids, storedZone.Id);
                var zoneName = Guard.Name(storedZone.Name, "Zone");
                Guard.UniqueName(hall.Zones.Select(zone => zone.Name), zoneName, "Zone");
                var zone = new Zone(new ZoneId(storedZone.Id), hall.Id, zoneName);
                hall.AddZone(zone);
                _runOrders.Add(zone.Id, new RunOrder(zone.Id));
            }
        }
    }

    private void RestoreTeams(IEnumerable<TeamSnapshot> teams, HashSet<Guid> ids)
    {
        foreach (var stored in teams)
        {
            Unique(ids, stored.Id);
            var name = Guard.Name(stored.Name, "Team");
            Guard.UniqueName(_teams.Select(team => team.Name), name, "Team");
            var team = new Team(new TeamId(stored.Id), name, Guard.OptionalName(stored.Club, "Club"));
            _teams.Add(team);

            foreach (var storedEntry in Stored(stored.Entries))
            {
                Unique(ids, storedEntry.Id);
                var entry = new Entry(
                    new EntryId(storedEntry.Id),
                    team.Id,
                    Guard.Name(storedEntry.Title, "Entry"),
                    Guard.OptionalName(storedEntry.Category, "Category"),
                    ValidMaxDuration(storedEntry.MaxDuration))
                {
                    Announcement = Guard.OptionalText(storedEntry.Announcement, "Announcement"),
                };
                team.AddEntry(entry);

                foreach (var storedTrack in Stored(storedEntry.Tracks))
                {
                    Unique(ids, storedTrack.Id);
                    var track = new Track(
                        new TrackId(storedTrack.Id), Guard.Name(storedTrack.Title, "Track"), ToAsset(storedTrack.Asset));
                    if (storedTrack.Start != TimeSpan.Zero || storedTrack.End is not null)
                    {
                        track.Trim(storedTrack.Start, storedTrack.End);
                    }

                    entry.AddTrack(track, index: null);
                }

                if (storedEntry.Sequence is { } sequence)
                {
                    entry.Sequence = new EntrySequence(
                        sequence.StartDelay,
                        [.. Stored(sequence.Transitions).Select(t => new TrackTransition(new TrackId(t.Track), t.Duration, t.Crossfade, t.Hold))],
                        sequence.FadeOut,
                        [.. Stored(sequence.CuePoints).Select(c => new CuePoint(c.Id, new TrackId(c.Track), c.At, c.Name, c.Kind, c.Value))])
                    {
                        FadeIn = sequence.FadeIn,
                        Curve = sequence.Curve,
                        Beats = [.. (sequence.Beats ?? []).Select(b => new BeatGrid(new TrackId(b.Track), b.Bpm, b.FirstBeat))],
                    }
                    .Validated(entry);
                }
            }
        }
    }

    private void RestoreRunOrders(IEnumerable<RunOrderSnapshot> runOrders, HashSet<Guid> ids)
    {
        foreach (var stored in runOrders)
        {
            var zoneId = new ZoneId(stored.ZoneId);
            SetSchedule(zoneId, stored.StartTime, stored.Changeover ?? TimeSpan.Zero);
            foreach (var item in Stored(stored.Items))
            {
                Unique(ids, item.Id);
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
                    var line = ProgramItem.ForBreak(itemId, Guard.Name(item.Label, "Break"));
                    line.Duration = ValidBreak(item.Duration);
                    GetRunOrder(zoneId).Insert(line, index: null);
                }
            }
        }
    }

    // A list the file leaves out or sets to null, or a null element in it.
    private static IEnumerable<T> Stored<T>(IEnumerable<T>? items)
        where T : class =>
        (items ?? throw new DomainException("A stored list is missing."))
            .Select(item => item ?? throw new DomainException("A stored list holds an empty element."));

    // Identifiers are random GUIDs, so one set covers every kind: two things
    // sharing one would make lookups and removals ambiguous.
    private static void Unique(HashSet<Guid> ids, Guid id)
    {
        if (!ids.Add(id))
        {
            throw new DomainException($"The identifier {id} is stored twice.");
        }
    }

    private static AudioAsset ToAsset(AudioAssetSnapshot? stored) =>
        stored is null
            ? throw new DomainException("A stored track or favorite has no music.")
            : new(stored.ContentHash, stored.FileName, stored.Duration)
        {
            Loudness = stored is { Loudness: { } lufs, Peak: { } peak }
                ? Music.Loudness.Create(lufs, peak) with
                {
                    LeadingSilence = Silence(stored.LeadingSilence, stored.Duration),
                    TrailingSilence = Silence(stored.TrailingSilence, stored.Duration),
                }
                : null,
        };

    // Silence is a hint, not a rule: a value that cannot be right is dropped.
    private static TimeSpan? Silence(TimeSpan? value, TimeSpan duration) =>
        value is { } v && v >= TimeSpan.Zero && v <= duration ? v : null;
}

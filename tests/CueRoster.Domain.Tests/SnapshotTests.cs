using CueRoster.Domain.Auditing;
using CueRoster.Domain.Snapshots;

namespace CueRoster.Domain.Tests;

/// <summary>Saving to and restoring from snapshots keeps everything, and rejects broken data.</summary>
public sealed class SnapshotTests
{
    [Fact]
    public void Round_trip_keeps_every_part_and_every_identifier()
    {
        var original = BuildEvent();

        var restored = CompetitionEvent.FromSnapshot(original.ToSnapshot());

        // Comparing snapshots compares all values, including nested lists.
        Assert.Equivalent(original.ToSnapshot(), restored.ToSnapshot(), strict: true);
        Assert.Equal(original.Id, restored.Id);
    }

    [Fact]
    public void Restored_event_still_enforces_rules()
    {
        var evt = BuildEvent();
        var restored = CompetitionEvent.FromSnapshot(evt.ToSnapshot());
        var entry = restored.Entries.First();
        var zone = restored.Zones.First().Id;

        var error = Assert.Throws<DomainException>(() => restored.ScheduleEntry(zone, entry.Id));

        Assert.Equal(DomainErrorCode.AlreadyScheduled, error.Code);
    }

    [Fact]
    public void Referenced_audio_lists_each_hash_once()
    {
        var evt = CompetitionEvent.Create("Event");
        var shared = TestAudio.Asset(100);
        var entry = evt.AddEntry(evt.RegisterTeam("A"), "Solo");
        evt.AttachTrack(entry, "One", shared);
        evt.AttachTrack(entry, "Again", shared);
        evt.AddFavorite("Break", TestAudio.Asset(200));

        Assert.Equal(2, evt.GetReferencedAudio().Count);
    }

    [Fact]
    public void Newer_format_is_rejected()
    {
        var snapshot = BuildEvent().ToSnapshot() with { FormatVersion = EventSnapshot.CurrentFormatVersion + 1 };

        Assert.Throws<DomainException>(() => CompetitionEvent.FromSnapshot(snapshot));
    }

    [Fact]
    public void Entry_scheduled_twice_in_the_file_is_rejected()
    {
        var snapshot = BuildEvent().ToSnapshot();
        var runOrder = snapshot.RunOrders[0];
        var duplicated = runOrder with { Items = [.. runOrder.Items, runOrder.Items[0] with { Id = Guid.NewGuid() }] };
        var broken = snapshot with { RunOrders = [duplicated, .. snapshot.RunOrders.Skip(1)] };

        var error = Assert.Throws<DomainException>(() => CompetitionEvent.FromSnapshot(broken));

        Assert.Equal(DomainErrorCode.AlreadyScheduled, error.Code);
    }

    [Fact]
    public void Line_pointing_at_a_missing_entry_is_rejected()
    {
        var snapshot = BuildEvent().ToSnapshot();
        var broken = snapshot with { Teams = [] };

        var error = Assert.Throws<DomainException>(() => CompetitionEvent.FromSnapshot(broken));

        Assert.Equal(DomainErrorCode.NotFound, error.Code);
    }

    [Fact]
    public void A_crafted_file_fails_cleanly_instead_of_crashing()
    {
        var snapshot = BuildEvent().ToSnapshot();
        var hall = snapshot.Halls[0];
        var sameZoneTwice = snapshot with
        {
            Halls = [hall with { Zones = [hall.Zones[0], hall.Zones[0] with { Name = "Copy" }] }, .. snapshot.Halls.Skip(1)],
        };
        var noTeams = snapshot with { Teams = null! };
        var team = snapshot.Teams[0];
        var entry = team.Entries[0];
        var noMusic = snapshot with
        {
            Teams = [team with { Entries = [entry with { Tracks = [entry.Tracks[0] with { Asset = null! }] }] }, .. snapshot.Teams.Skip(1)],
        };
        var endless = snapshot with
        {
            Teams = [team with { Entries = [entry with { MaxDuration = TimeSpan.FromDays(400) }] }, .. snapshot.Teams.Skip(1)],
        };

        foreach (var broken in new[] { sameZoneTwice, noTeams, noMusic, endless })
        {
            Assert.Throws<DomainException>(() => CompetitionEvent.FromSnapshot(broken));
        }
    }

    private static CompetitionEvent BuildEvent()
    {
        var evt = CompetitionEvent.Create("Spring Competition 2027", new DateOnly(2027, 3, 13));
        var hall = evt.AddHall("Hall A");
        var zone1 = evt.AddZone(hall, "Zone 1");
        evt.AddZone(hall, "Zone 2");
        evt.AddZone(evt.AddHall("Hall B"), "Zone 1");

        var team = evt.RegisterTeam("Fjordbyen Drillkorps", "Fjordbyen IL");
        var squad = evt.AddEntry(team, "Squad senior", "Squad", TimeSpan.FromSeconds(270));
        evt.AttachTrack(squad, "Entrance", TestAudio.Asset(31));
        var routine = evt.AttachTrack(squad, "Routine", TestAudio.Asset(240));
        evt.TrimTrack(squad, routine, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(239));
        var solo = evt.AddEntry(evt.RegisterTeam("Nordlys Drill"), "Solo");

        evt.ScheduleEntry(zone1, squad);
        evt.AddBreak(zone1, "Prize-giving");
        evt.ScheduleEntry(zone1, solo);
        evt.AddFavorite("Break music", TestAudio.Asset(240));
        evt.ChangeLog.Append(new ChangeLogEntry(
            new DateTimeOffset(2027, 3, 13, 10, 0, 0, TimeSpan.FromHours(1)), "Ingrid", "PC-1", zone1, "AddBreak", "{}"));
        return evt;
    }
}

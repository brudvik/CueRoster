using CueRoster.Domain.Snapshots;

namespace CueRoster.Domain.Tests;

/// <summary>A zone package holds one zone and only what it needs.</summary>
public sealed class ZonePackageTests
{
    [Fact]
    public void Package_keeps_one_zone_its_entries_and_their_music_only()
    {
        var evt = CompetitionEvent.Create("Vårstevnet");
        var hall = evt.AddHall("Hall A");
        var first = evt.AddZone(hall, "Sone 1");
        var second = evt.AddZone(hall, "Sone 2");
        var team = evt.RegisterTeam("Drillklubben");
        var here = evt.AddEntry(team, "Solo");
        var there = evt.AddEntry(team, "Duo");
        evt.AttachTrack(here, "Solo", TestAudio.Asset(120));
        evt.AttachTrack(there, "Duo", TestAudio.Asset(130));
        evt.AddFavorite("Pause", TestAudio.Asset(60));
        evt.ScheduleEntry(first, here);
        evt.AddBreak(first, "Pause");
        evt.ScheduleEntry(second, there);

        var package = CompetitionEvent.FromSnapshot(ZonePackage.Create(evt.ToSnapshot(), first.Value));

        Assert.Equal(evt.Id, package.Id);
        Assert.Equal(first, Assert.Single(package.Zones).Id);
        Assert.Equal(here, Assert.Single(package.Entries).Id);
        Assert.Equal(2, package.GetRunOrder(first).Items.Count);
        Assert.Equal(2, package.GetReferencedAudio().Count);
    }

    [Fact]
    public void An_unknown_zone_is_rejected()
    {
        var snapshot = CompetitionEvent.Create("Event").ToSnapshot();

        var error = Assert.Throws<DomainException>(() => ZonePackage.Create(snapshot, Guid.NewGuid()));

        Assert.Equal(DomainErrorCode.NotFound, error.Code);
    }
}

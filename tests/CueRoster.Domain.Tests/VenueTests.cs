namespace CueRoster.Domain.Tests;

/// <summary>Halls and zones: names, uniqueness and run-order lifecycle.</summary>
public sealed class VenueTests
{
    [Fact]
    public void Create_trims_the_name_and_starts_empty()
    {
        var evt = CompetitionEvent.Create("  Spring Competition 2027  ", new DateOnly(2027, 3, 13));

        Assert.Equal("Spring Competition 2027", evt.Name);
        Assert.Equal(new DateOnly(2027, 3, 13), evt.Date);
        Assert.Empty(evt.Halls);
        Assert.Empty(evt.Teams);
        Assert.Empty(evt.ChangeLog.Entries);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Create_without_a_name_is_rejected(string? name)
    {
        var error = Assert.Throws<DomainException>(() => CompetitionEvent.Create(name!));

        Assert.Equal(DomainErrorCode.NameRequired, error.Code);
    }

    [Fact]
    public void A_name_longer_than_the_limit_is_rejected()
    {
        var error = Assert.Throws<DomainException>(
            () => CompetitionEvent.Create(new string('x', Guard.MaxNameLength + 1)));

        Assert.Equal(DomainErrorCode.NameTooLong, error.Code);
    }

    [Fact]
    public void Hall_names_must_be_unique_ignoring_case()
    {
        var evt = CompetitionEvent.Create("Event");
        evt.AddHall("Hall A");

        var error = Assert.Throws<DomainException>(() => evt.AddHall("hall a"));

        Assert.Equal(DomainErrorCode.DuplicateName, error.Code);
        Assert.Single(evt.Halls);
    }

    [Fact]
    public void Zone_names_are_unique_per_hall_but_may_repeat_across_halls()
    {
        var evt = CompetitionEvent.Create("Event");
        var hallA = evt.AddHall("Hall A");
        var hallB = evt.AddHall("Hall B");

        evt.AddZone(hallA, "Zone 1");
        evt.AddZone(hallB, "Zone 1");

        Assert.Throws<DomainException>(() => evt.AddZone(hallA, "Zone 1"));
        Assert.Equal(2, evt.Zones.Count());
    }

    [Fact]
    public void Adding_a_zone_gives_it_an_empty_run_order()
    {
        var evt = CompetitionEvent.Create("Event");
        var zone = evt.AddZone(evt.AddHall("Hall A"), "Zone 1");

        Assert.Empty(evt.GetRunOrder(zone).Items);
    }

    [Fact]
    public void Renaming_a_hall_to_its_own_name_in_other_case_is_allowed()
    {
        var evt = CompetitionEvent.Create("Event");
        var hall = evt.AddHall("Hall A");

        evt.RenameHall(hall, "HALL A");

        Assert.Equal("HALL A", evt.GetHall(hall).Name);
    }

    [Fact]
    public void Renaming_a_zone_to_a_sibling_name_is_rejected()
    {
        var evt = CompetitionEvent.Create("Event");
        var hall = evt.AddHall("Hall A");
        evt.AddZone(hall, "Zone 1");
        var zone2 = evt.AddZone(hall, "Zone 2");

        var error = Assert.Throws<DomainException>(() => evt.RenameZone(zone2, "Zone 1"));

        Assert.Equal(DomainErrorCode.DuplicateName, error.Code);
        Assert.Equal("Zone 2", evt.GetZone(zone2).Name);
    }

    [Fact]
    public void Removing_a_hall_removes_its_zones_and_their_run_orders()
    {
        var evt = CompetitionEvent.Create("Event");
        var hall = evt.AddHall("Hall A");
        var zone = evt.AddZone(hall, "Zone 1");

        evt.RemoveHall(hall);

        Assert.Empty(evt.Halls);
        Assert.Equal(DomainErrorCode.NotFound, Assert.Throws<DomainException>(() => evt.GetRunOrder(zone)).Code);
    }

    [Fact]
    public void Removing_a_zone_keeps_its_entries_registered_and_free_to_schedule()
    {
        var evt = CompetitionEvent.Create("Event");
        var hall = evt.AddHall("Hall A");
        var zone1 = evt.AddZone(hall, "Zone 1");
        var zone2 = evt.AddZone(hall, "Zone 2");
        var entry = evt.AddEntry(evt.RegisterTeam("Nordlys Drill"), "Routine");
        evt.ScheduleEntry(zone1, entry);

        evt.RemoveZone(zone1);

        Assert.Null(evt.FindScheduledZone(entry));
        evt.ScheduleEntry(zone2, entry);
        Assert.Equal(zone2, evt.FindScheduledZone(entry));
    }

    [Fact]
    public void Unknown_ids_give_NotFound()
    {
        var evt = CompetitionEvent.Create("Event");

        Assert.Equal(DomainErrorCode.NotFound, Assert.Throws<DomainException>(() => evt.GetHall(HallId.New())).Code);
        Assert.Equal(DomainErrorCode.NotFound, Assert.Throws<DomainException>(() => evt.AddZone(HallId.New(), "Z")).Code);
    }
}

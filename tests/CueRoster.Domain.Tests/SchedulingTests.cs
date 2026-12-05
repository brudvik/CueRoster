using CueRoster.Domain.Scheduling;

namespace CueRoster.Domain.Tests;

/// <summary>Run orders: scheduling, breaks, moving and removing lines.</summary>
public sealed class SchedulingTests
{
    private readonly CompetitionEvent _evt = CompetitionEvent.Create("Event");
    private readonly ZoneId _zone1;
    private readonly ZoneId _zone2;
    private readonly TeamId _team;

    public SchedulingTests()
    {
        var hall = _evt.AddHall("Hall A");
        _zone1 = _evt.AddZone(hall, "Zone 1");
        _zone2 = _evt.AddZone(hall, "Zone 2");
        _team = _evt.RegisterTeam("Nordlys Drill");
    }

    [Fact]
    public void Entries_and_breaks_appear_in_the_order_given()
    {
        var squad = _evt.AddEntry(_team, "Squad");
        var solo = _evt.AddEntry(_team, "Solo");

        _evt.ScheduleEntry(_zone1, squad);
        _evt.AddBreak(_zone1, "Prize-giving");
        _evt.ScheduleEntry(_zone1, solo, index: 0);

        var items = _evt.GetRunOrder(_zone1).Items;
        Assert.Equal(solo, items[0].EntryId);
        Assert.Equal(squad, items[1].EntryId);
        Assert.Equal(ProgramItemKind.Break, items[2].Kind);
        Assert.Equal("Prize-giving", items[2].Label);
    }

    [Fact]
    public void An_entry_cannot_be_scheduled_twice_in_the_same_zone()
    {
        var entry = _evt.AddEntry(_team, "Squad");
        _evt.ScheduleEntry(_zone1, entry);

        var error = Assert.Throws<DomainException>(() => _evt.ScheduleEntry(_zone1, entry));

        Assert.Equal(DomainErrorCode.AlreadyScheduled, error.Code);
    }

    [Fact]
    public void An_entry_cannot_be_scheduled_in_two_zones()
    {
        var entry = _evt.AddEntry(_team, "Squad");
        _evt.ScheduleEntry(_zone1, entry);

        var error = Assert.Throws<DomainException>(() => _evt.ScheduleEntry(_zone2, entry));

        Assert.Equal(DomainErrorCode.AlreadyScheduled, error.Code);
        Assert.Empty(_evt.GetRunOrder(_zone2).Items);
    }

    [Fact]
    public void Moving_a_line_changes_the_order()
    {
        var a = _evt.ScheduleEntry(_zone1, _evt.AddEntry(_team, "A"));
        var b = _evt.ScheduleEntry(_zone1, _evt.AddEntry(_team, "B"));
        var c = _evt.ScheduleEntry(_zone1, _evt.AddEntry(_team, "C"));

        _evt.MoveProgramItem(_zone1, c, 0);

        Assert.Equal([c, a, b], _evt.GetRunOrder(_zone1).Items.Select(item => item.Id));
    }

    [Fact]
    public void Moving_a_line_outside_the_list_is_rejected_and_nothing_changes()
    {
        var a = _evt.ScheduleEntry(_zone1, _evt.AddEntry(_team, "A"));
        var b = _evt.ScheduleEntry(_zone1, _evt.AddEntry(_team, "B"));

        var error = Assert.Throws<DomainException>(() => _evt.MoveProgramItem(_zone1, a, 5));

        Assert.Equal(DomainErrorCode.IndexOutOfRange, error.Code);
        Assert.Equal([a, b], _evt.GetRunOrder(_zone1).Items.Select(item => item.Id));
    }

    [Fact]
    public void A_removed_line_frees_the_entry_for_scheduling_again()
    {
        var entry = _evt.AddEntry(_team, "Squad");
        var line = _evt.ScheduleEntry(_zone1, entry);

        _evt.RemoveProgramItem(_zone1, line);

        Assert.Null(_evt.FindScheduledZone(entry));
        _evt.ScheduleEntry(_zone2, entry);
    }

    [Fact]
    public void Only_breaks_can_be_renamed_as_breaks()
    {
        var line = _evt.ScheduleEntry(_zone1, _evt.AddEntry(_team, "Squad"));
        var pause = _evt.AddBreak(_zone1, "Break");

        _evt.RenameBreak(_zone1, pause, "Lunch");

        Assert.Equal("Lunch", _evt.GetRunOrder(_zone1).FindItem(pause)!.Label);
        Assert.Throws<DomainException>(() => _evt.RenameBreak(_zone1, line, "Nope"));
    }

    [Fact]
    public void Scheduling_an_unknown_entry_gives_NotFound()
    {
        var error = Assert.Throws<DomainException>(() => _evt.ScheduleEntry(_zone1, EntryId.New()));

        Assert.Equal(DomainErrorCode.NotFound, error.Code);
    }
}

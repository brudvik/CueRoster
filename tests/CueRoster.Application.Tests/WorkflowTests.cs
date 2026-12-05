using CueRoster.Application.Events;
using CueRoster.Application.Favorites;
using CueRoster.Application.Queries;
using CueRoster.Application.Scheduling;
using CueRoster.Application.Session;
using CueRoster.Application.Teams;
using CueRoster.Application.Venues;
using CueRoster.Domain;
using CueRoster.Domain.Scheduling;

namespace CueRoster.Application.Tests;

/// <summary>
/// The organiser's workflow end to end through the dispatcher: set up the
/// event, register teams and music, schedule, and read it back for the UI.
/// </summary>
public sealed class WorkflowTests
{
    private readonly TestHost _host = new();

    [Fact]
    public async Task Commands_need_an_open_event()
    {
        await Assert.ThrowsAsync<NoEventOpenException>(() => _host.Send(new AddHall("Hall A")));
        await Assert.ThrowsAsync<NoEventOpenException>(() => _host.Query(new GetEventOverview()));
    }

    [Fact]
    public async Task Run_order_shows_entries_tracks_breaks_and_overruns()
    {
        var (zone, squad, solo) = await SetUpSpringCompetitionAsync();

        var view = await _host.Query(new GetRunOrder(zone));

        Assert.Equal("Zone 1", view.ZoneName);
        Assert.Equal("Hall A", view.HallName);
        Assert.Equal(3, view.Lines.Count);

        var first = view.Lines[0].Entry!;
        Assert.Equal(squad, first.Entry);
        Assert.Equal("Fjordbyen Drillkorps", first.TeamName);
        Assert.Equal(["Entrance", "Routine", "Exit"], first.Tracks.Select(track => track.Title));
        Assert.Equal(TimeSpan.FromSeconds(296), first.TotalDuration);
        Assert.Equal(TimeSpan.FromSeconds(26), first.Overrun);

        Assert.Equal(ProgramItemKind.Break, view.Lines[1].Kind);
        Assert.Equal("Prize-giving", view.Lines[1].BreakLabel);

        Assert.Equal(solo, view.Lines[2].Entry!.Entry);
        Assert.Null(view.Lines[2].Entry!.Overrun);
    }

    [Fact]
    public async Task Overview_counts_halls_zones_teams_and_unscheduled_entries()
    {
        await SetUpSpringCompetitionAsync();
        var team = await _host.Send(new RegisterTeam("Kystlaget", null));
        await _host.Send(new AddEntry(team, "Duo junior", null, null));

        var overview = await _host.Query(new GetEventOverview());

        Assert.Equal("Spring Competition 2027", overview.Name);
        var hall = Assert.Single(overview.Halls);
        Assert.Equal(["Zone 1", "Zone 2"], hall.Zones.Select(zone => zone.Name));
        Assert.Equal(2, hall.Zones[0].ScheduledEntryCount);
        Assert.Equal(3, overview.TeamCount);
        Assert.Equal(3, overview.EntryCount);
        Assert.Equal(1, overview.UnscheduledEntryCount);
        Assert.Equal(1, overview.FavoriteCount);
    }

    [Fact]
    public async Task Validation_finds_what_needs_fixing_before_the_show()
    {
        await SetUpSpringCompetitionAsync();
        var team = await _host.Send(new RegisterTeam("Kystlaget", null));
        await _host.Send(new AddEntry(team, "Duo junior", null, null));

        var issues = await _host.Query(new GetValidationIssues());

        Assert.Contains(issues, issue => issue.Kind == ValidationIssueKind.EntryOverMaxDuration
            && issue.Subject == "Fjordbyen Drillkorps – Squad senior" && issue.Overrun == TimeSpan.FromSeconds(26));
        Assert.Contains(issues, issue => issue.Kind == ValidationIssueKind.EntryWithoutTracks
            && issue.Subject == "Kystlaget – Duo junior");
        Assert.Contains(issues, issue => issue.Kind == ValidationIssueKind.EntryNotScheduled
            && issue.Subject == "Kystlaget – Duo junior");
        Assert.Contains(issues, issue => issue.Kind == ValidationIssueKind.ZoneWithoutEntries
            && issue.Subject == "Hall A – Zone 2");
        Assert.Equal(4, issues.Count);
    }

    [Fact]
    public async Task A_volunteer_can_reorder_the_run_order_on_the_day()
    {
        var (zone, _, solo) = await SetUpSpringCompetitionAsync();
        var view = await _host.Query(new GetRunOrder(zone));

        await _host.Send(new MoveProgramItem(zone, view.Lines[2].Item, 0));

        var after = await _host.Query(new GetRunOrder(zone));
        Assert.Equal(solo, after.Lines[0].Entry!.Entry);
    }

    [Fact]
    public async Task Domain_rule_violations_reach_the_caller_unchanged()
    {
        var (zone, squad, _) = await SetUpSpringCompetitionAsync();

        var error = await Assert.ThrowsAsync<DomainException>(() => _host.Send(new ScheduleEntry(zone, squad, null)));

        Assert.Equal(DomainErrorCode.AlreadyScheduled, error.Code);
    }

    /// <summary>
    /// One hall with two zones, two teams, one entry over its maximum time,
    /// a break and an event favorite. Returns zone 1 and the two entries.
    /// </summary>
    private async Task<(ZoneId Zone, EntryId Squad, EntryId Solo)> SetUpSpringCompetitionAsync()
    {
        await _host.Send(new CreateEvent("Spring Competition 2027", new DateOnly(2027, 3, 13)));
        var hall = await _host.Send(new AddHall("Hall A"));
        var zone = await _host.Send(new AddZone(hall, "Zone 1"));
        await _host.Send(new AddZone(hall, "Zone 2"));

        var fjordbyen = await _host.Send(new RegisterTeam("Fjordbyen Drillkorps", null));
        var squad = await _host.Send(new AddEntry(fjordbyen, "Squad senior", "Squad", TimeSpan.FromSeconds(270)));
        await _host.Send(new AttachTrack(squad, "Entrance", TestHost.Audio(31), null));
        await _host.Send(new AttachTrack(squad, "Routine", TestHost.Audio(238), null));
        await _host.Send(new AttachTrack(squad, "Exit", TestHost.Audio(27), null));

        var nordlys = await _host.Send(new RegisterTeam("Nordlys Drill", null));
        var solo = await _host.Send(new AddEntry(nordlys, "Solo junior", "Solo", TimeSpan.FromSeconds(150)));
        await _host.Send(new AttachTrack(solo, "Routine", TestHost.Audio(142), null));

        await _host.Send(new ScheduleEntry(zone, squad, null));
        await _host.Send(new AddBreak(zone, "Prize-giving", null));
        await _host.Send(new ScheduleEntry(zone, solo, null));
        await _host.Send(new AddFavorite("Break music", TestHost.Audio(240)));

        return (zone, squad, solo);
    }
}

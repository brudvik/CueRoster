using CueRoster.Application.Events;
using CueRoster.Application.Queries;
using CueRoster.Application.Scheduling;
using CueRoster.Application.Venues;
using CueRoster.Domain;

namespace CueRoster.Application.Tests;

/// <summary>
/// Every change is logged with time, operator, machine and zone, so organisers
/// can answer for changes made on the day.
/// </summary>
public sealed class ChangeLogTests
{
    private readonly TestHost _host = new();

    [Fact]
    public async Task Creating_an_event_is_the_first_log_entry()
    {
        await _host.Send(new CreateEvent("Spring Competition 2027", null));

        var log = await _host.Query(new GetChangeLog(null));

        var entry = Assert.Single(log);
        Assert.Equal(nameof(CreateEvent), entry.Action);
        Assert.Equal(TestHost.Start, entry.Timestamp);
        Assert.Equal(Environment.MachineName, entry.Machine);
        Assert.Contains("Spring Competition 2027", entry.Details, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Changes_record_the_operator_and_zone_that_made_them()
    {
        var zone = await CreateEventWithZoneAsync();
        await _host.Send(new SetOperator("Ingrid Hansen", zone));
        _host.Clock.Advance(TimeSpan.FromMinutes(5));

        await _host.Send(new AddBreak(zone, "Lunch", null));

        var last = (await _host.Query(new GetChangeLog(null)))[^1];
        Assert.Equal(nameof(AddBreak), last.Action);
        Assert.Equal("Ingrid Hansen", last.Operator);
        Assert.Equal(zone, last.Zone);
        Assert.Equal(TestHost.Start.AddMinutes(5), last.Timestamp);
        Assert.Contains("Lunch", last.Details, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Taking_over_a_zone_is_itself_logged()
    {
        var zone = await CreateEventWithZoneAsync();

        await _host.Send(new SetOperator("Ingrid Hansen", zone));

        var last = (await _host.Query(new GetChangeLog(null)))[^1];
        Assert.Equal(nameof(SetOperator), last.Action);
        Assert.Equal("Ingrid Hansen", last.Operator);
        Assert.Equal(zone, last.Zone);
    }

    [Fact]
    public async Task Failed_commands_are_not_logged()
    {
        await CreateEventWithZoneAsync();
        var before = (await _host.Query(new GetChangeLog(null))).Count;

        await Assert.ThrowsAsync<DomainException>(() => _host.Send(new AddHall("Hall A")));

        Assert.Equal(before, (await _host.Query(new GetChangeLog(null))).Count);
    }

    [Fact]
    public async Task Queries_are_not_logged()
    {
        await CreateEventWithZoneAsync();
        var before = (await _host.Query(new GetChangeLog(null))).Count;

        await _host.Query(new GetEventOverview());
        await _host.Query(new GetValidationIssues());

        Assert.Equal(before, (await _host.Query(new GetChangeLog(null))).Count);
    }

    [Fact]
    public async Task The_log_can_be_filtered_by_zone()
    {
        var zone1 = await CreateEventWithZoneAsync();
        var zone2 = await _host.Send(new AddZone(_host.Session.Current!.Halls[0].Id, "Zone 2"));
        await _host.Send(new SetOperator("Ingrid", zone1));
        await _host.Send(new AddBreak(zone1, "Lunch", null));
        await _host.Send(new SetOperator("Ola", zone2));
        await _host.Send(new AddBreak(zone2, "Lunch", null));

        var zone2Log = await _host.Query(new GetChangeLog(zone2));

        Assert.All(zone2Log, entry => Assert.Equal("Ola", entry.Operator));
        Assert.Equal(2, zone2Log.Count);
    }

    [Fact]
    public async Task A_change_marks_the_event_as_unsaved()
    {
        await CreateEventWithZoneAsync();
        _host.Session.MarkSaved("spring.cueroster");

        await _host.Send(new RenameEvent("Spring Cup 2027"));

        Assert.True(_host.Session.HasUnsavedChanges);
    }

    [Fact]
    public async Task Giving_the_operator_is_logged_but_leaves_a_saved_event_unchanged()
    {
        var zone = await CreateEventWithZoneAsync();
        _host.Session.MarkSaved("spring.cueroster");

        await _host.Send(new SetOperator("Ingrid Hansen", zone));

        Assert.False(_host.Session.HasUnsavedChanges);
        Assert.Equal(nameof(SetOperator), (await _host.Query(new GetChangeLog(null)))[^1].Action);
    }

    private async Task<ZoneId> CreateEventWithZoneAsync()
    {
        await _host.Send(new CreateEvent("Spring Competition 2027", null));
        var hall = await _host.Send(new AddHall("Hall A"));
        return await _host.Send(new AddZone(hall, "Zone 1"));
    }
}

using CueRoster.Application.Events;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Application.Scheduling;
using CueRoster.Application.Teams;
using CueRoster.Application.Venues;
using CueRoster.Domain;

namespace CueRoster.Application.Tests;

/// <summary>Planned start times and how far behind the show is.</summary>
public sealed class ScheduleTests
{
    private readonly TestHost _host = new();
    private ZoneId _zone;
    private readonly List<ProgramItemId> _lines = [];

    /// <summary>The time now on the test clock, as a time of day.</summary>
    private TimeOnly Now => TimeOnly.FromDateTime(_host.Clock.GetLocalNow().DateTime);

    /// <summary>
    /// Three lines: an entry with a 3-minute maximum, one without a maximum
    /// (2 minutes of music), then a 15-minute break; 1 minute changeover.
    /// </summary>
    private async Task SetUp(TimeOnly start)
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        _zone = await _host.Send(new AddZone(await _host.Send(new AddHall("Hall A")), "Sone 1"));
        var team = await _host.Send(new RegisterTeam("Fjordbyen Drill", null));
        var first = await _host.Send(new AddEntry(team, "Åpning", null, TimeSpan.FromMinutes(3)));
        await _host.Send(new AttachTrack(first, "Åpning", TestHost.Audio(150), null));
        var second = await _host.Send(new AddEntry(team, "Solo", null, null));
        await _host.Send(new AttachTrack(second, "Solo", TestHost.Audio(120), null));
        _lines.Add(await _host.Send(new ScheduleEntry(_zone, first, null)));
        _lines.Add(await _host.Send(new ScheduleEntry(_zone, second, null)));
        _lines.Add(await _host.Send(new AddBreak(_zone, "Lunsj", null)));
        await _host.Send(new SetBreakDuration(_zone, _lines[2], TimeSpan.FromMinutes(15)));
        await _host.Send(new SetSchedule(_zone, start, TimeSpan.FromMinutes(1)));
    }

    private Task<ScheduleView> Schedule() => _host.Query(new GetSchedule(_zone));

    [Fact]
    public async Task Each_line_starts_after_the_maximum_time_or_music_and_the_changeover()
    {
        await SetUp(new TimeOnly(10, 0));

        var schedule = await Schedule();

        Assert.Equal(
            [new TimeOnly(10, 0), new TimeOnly(10, 4), new TimeOnly(10, 7)],
            schedule.Lines.Select(l => l.Planned!.Value));
        Assert.Equal(new TimeOnly(10, 22), schedule.ExpectedEnd);
    }

    [Fact]
    public async Task A_late_start_shows_as_delay_and_moves_the_expected_times()
    {
        var start = Now;
        await SetUp(start);
        await _host.Send(new SelectPlaybackZone(_zone));
        _host.Clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(TimeSpan.FromMinutes(5), (await Schedule()).Delay);    // not started, and late

        await _host.Send(new Go());
        _host.Clock.Advance(TimeSpan.FromMinutes(1));

        var schedule = await Schedule();
        Assert.Equal(TimeSpan.FromMinutes(5), schedule.Delay);
        Assert.Null(schedule.Lines[0].Expected);                              // already played
        Assert.Equal(start.AddMinutes(9), schedule.Lines[1].Expected);
    }

    [Fact]
    public async Task An_entry_running_long_makes_the_next_one_late()
    {
        await SetUp(Now);
        await _host.Send(new SelectPlaybackZone(_zone));
        await _host.Send(new Go());                                          // on time

        _host.Clock.Advance(TimeSpan.FromMinutes(6));                        // the next was planned after 4

        Assert.Equal(TimeSpan.FromMinutes(2), (await Schedule()).Delay);
    }

    [Fact]
    public async Task Without_a_start_time_there_is_no_schedule()
    {
        await SetUp(new TimeOnly(10, 0));
        await _host.Send(new SetSchedule(_zone, null, TimeSpan.Zero));

        var schedule = await Schedule();

        Assert.False(schedule.IsPlanned);
        Assert.All(schedule.Lines, l => Assert.Null(l.Planned));
    }

    [Fact]
    public async Task On_another_day_than_the_event_no_delay_is_shown()
    {
        // A rehearsal the day before must not say the show is hours late.
        await SetUp(Now);
        await _host.Send(new SetEventDate(DateOnly.FromDateTime(_host.Clock.GetLocalNow().DateTime).AddDays(1)));
        await _host.Send(new SelectPlaybackZone(_zone));
        _host.Clock.Advance(TimeSpan.FromMinutes(5));

        var schedule = await Schedule();

        Assert.Null(schedule.Delay);
        Assert.Equal(Now.AddMinutes(-5), schedule.Lines[0].Planned);
    }

    [Fact]
    public async Task On_the_event_day_the_delay_is_shown()
    {
        await SetUp(Now);
        await _host.Send(new SetEventDate(DateOnly.FromDateTime(_host.Clock.GetLocalNow().DateTime)));
        await _host.Send(new SelectPlaybackZone(_zone));
        _host.Clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(TimeSpan.FromMinutes(5), (await Schedule()).Delay);
    }

    [Fact]
    public async Task Without_a_date_a_start_many_hours_off_shows_no_delay()
    {
        await SetUp(Now.AddHours(5));
        await _host.Send(new SelectPlaybackZone(_zone));

        Assert.Null((await Schedule()).Delay);
    }
}

using CueRoster.Application.Events;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Application.Reports;
using CueRoster.Application.Scheduling;
using CueRoster.Application.Teams;
using CueRoster.Application.Venues;
using CueRoster.Domain;

namespace CueRoster.Application.Tests;

/// <summary>The time report: how long every entry's music actually played.</summary>
public sealed class TimeReportTests
{
    private readonly TestHost _host = new();

    [Fact]
    public async Task Played_time_is_logged_and_summed_per_entry_with_a_restart_counted_once()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        var zone = await _host.Send(new AddZone(await _host.Send(new AddHall("Hall A")), "Sone 1"));
        var team = await _host.Send(new RegisterTeam("Fjordbyen", null));
        var show = await _host.Send(new AddEntry(team, "Show", null, TimeSpan.FromSeconds(60)));
        await _host.Send(new AttachTrack(show, "Innmarsj", TestHost.Audio(20), null));
        await _host.Send(new AttachTrack(show, "Program", TestHost.Audio(60), null));
        await _host.Send(new ScheduleEntry(zone, show, null));
        var solo = await _host.Send(new AddEntry(team, "Solo", null, null));
        await _host.Send(new AttachTrack(solo, "Solo", TestHost.Audio(60), null));
        await _host.Send(new ScheduleEntry(zone, solo, null));
        await _host.Send(new SelectPlaybackZone(zone));

        await _host.Send(new Go());
        _host.Sound.Playing.Position = TimeSpan.FromSeconds(20);    // march-in plays to the end
        await _host.Send(new Go());
        _host.Sound.Playing.Position = TimeSpan.FromSeconds(10);    // program: cut off at 10 s ...
        await _host.Send(new StepBack());
        await _host.Send(new Go());
        _host.Sound.Playing.Position = TimeSpan.FromSeconds(50);    // ... and restarted, 50 s
        await _host.Send(new StopPlayback(TimeSpan.Zero));
        await _host.Query(new GetPlaybackStatus());                 // the screen's poll writes the log

        var report = await _host.Query(new GetTimeReport(zone));

        Assert.Equal(TimeSpan.FromSeconds(70), report.Lines[0].Played);
        Assert.Equal(TimeSpan.FromSeconds(10), report.Lines[0].Overrun);
        Assert.NotNull(report.Lines[0].StartedAt);
        Assert.Null(report.Lines[1].Played);
        Assert.Equal(3, (await _host.Query(new GetChangeLog(null))).Count(l => l.Action == PlayedTrackLog.Action));
    }
}

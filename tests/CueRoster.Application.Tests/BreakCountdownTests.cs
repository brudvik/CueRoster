using CueRoster.Application.Display;
using CueRoster.Application.Events;
using CueRoster.Application.Playback;
using CueRoster.Application.Scheduling;
using CueRoster.Application.Teams;
using CueRoster.Application.Venues;

namespace CueRoster.Application.Tests;

/// <summary>The countdown of a break GO has passed.</summary>
public sealed class BreakCountdownTests
{
    private readonly TestHost _host = new();

    [Fact]
    public async Task A_break_with_a_length_counts_down_and_warns_near_the_end()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        var zone = await _host.Send(new AddZone(await _host.Send(new AddHall("Hall A")), "Sone 1"));
        var entry = await _host.Send(new AddEntry(await _host.Send(new RegisterTeam("Fjordbyen", null)), "Show", null, null));
        await _host.Send(new AttachTrack(entry, "Show", TestHost.Audio(60), null));
        await _host.Send(new ScheduleEntry(zone, entry, null));
        var pause = await _host.Send(new AddBreak(zone, "Premieutdeling", null));
        await _host.Send(new SetBreakDuration(zone, pause, TimeSpan.FromMinutes(10)));
        await _host.Send(new SelectPlaybackZone(zone));

        await _host.Send(new Go());
        Assert.Null(await _host.Query(new GetBreakCountdown()));      // a team, not a break

        await _host.Send(new Go());                                    // passes the break
        _host.Clock.Advance(TimeSpan.FromMinutes(4));
        var running = (await _host.Query(new GetBreakCountdown()))!;
        Assert.Equal(("Premieutdeling", TimeSpan.FromMinutes(6), false), (running.Label, running.Remaining, running.IsEnding));
        Assert.Equal(TimeSpan.FromMinutes(6), (await _host.Query(new GetHallDisplay()))!.BreakRemaining);

        _host.Clock.Advance(TimeSpan.FromMinutes(6.5));
        var over = (await _host.Query(new GetBreakCountdown()))!;
        Assert.True(over.IsEnding);
        Assert.True(over.IsOver);
    }
}

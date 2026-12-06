using CueRoster.Application.Display;
using CueRoster.Application.Events;
using CueRoster.Application.Playback;
using CueRoster.Application.Scheduling;
using CueRoster.Application.Teams;
using CueRoster.Application.Venues;
using CueRoster.Domain;

namespace CueRoster.Application.Tests;

/// <summary>What the hall screen shows: on the floor, next, and who gets ready.</summary>
public sealed class HallDisplayTests
{
    private readonly TestHost _host = new();

    [Fact]
    public async Task The_screen_follows_GO_with_the_next_teams_and_their_times()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        var zone = await _host.Send(new AddZone(await _host.Send(new AddHall("Hall A")), "Sone 1"));
        foreach (var name in new[] { "Fjordbyen", "Sjøstjerna", "Bølgen" })
        {
            var team = await _host.Send(new RegisterTeam(name, null));
            var entry = await _host.Send(new AddEntry(team, "Show", "Junior", TimeSpan.FromMinutes(3)));
            await _host.Send(new AttachTrack(entry, "Show", TestHost.Audio(150), null));
            await _host.Send(new ScheduleEntry(zone, entry, null));
        }

        await _host.Send(new SetSchedule(zone, new TimeOnly(10, 0), TimeSpan.FromMinutes(1)));
        await _host.Send(new SelectPlaybackZone(zone));
        Assert.Null((await _host.Query(new GetHallDisplay()))!.Now);

        await _host.Send(new Go());
        var display = (await _host.Query(new GetHallDisplay()))!;

        Assert.Equal(("Hall A", "Sone 1", "Vårstevnet"), (display.HallName, display.ZoneName, display.EventName));
        Assert.Equal(("Fjordbyen", "Show · Junior"), (display.Now!.Title, display.Now.Detail));
        Assert.Equal(["Sjøstjerna", "Bølgen"], display.Upcoming.Select(l => l.Title));
        Assert.NotNull(display.Upcoming[0].Expected);
    }

    [Fact]
    public async Task Without_a_zone_there_is_nothing_to_show()
    {
        Assert.Null(await _host.Query(new GetHallDisplay()));
    }
}

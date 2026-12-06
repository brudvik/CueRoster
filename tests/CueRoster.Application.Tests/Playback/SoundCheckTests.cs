using CueRoster.Application.Events;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Application.Scheduling;
using CueRoster.Application.Teams;
using CueRoster.Application.Venues;

namespace CueRoster.Application.Tests.Playback;

/// <summary>The list of opening seconds played in a sound check.</summary>
public sealed class SoundCheckTests
{
    [Fact]
    public async Task Every_track_is_listed_in_playing_order_from_its_start_point_and_breaks_are_skipped()
    {
        var host = new TestHost();
        await host.Send(new CreateEvent("Vårstevnet", null));
        var zone = await host.Send(new AddZone(await host.Send(new AddHall("Hall A")), "Sone 1"));
        var first = await host.Send(new AddEntry(await host.Send(new RegisterTeam("Fjordbyen", null)), "Show", null, null));
        var entrance = await host.Send(new AttachTrack(first, "Innmarsj", TestHost.Audio(6), null));
        var program = await host.Send(new AttachTrack(first, "Program", TestHost.Audio(120), null));
        await host.Send(new TrimTrack(first, program, TimeSpan.FromSeconds(3), null));
        var silent = await host.Send(new AddEntry(await host.Send(new RegisterTeam("Sjøstjerna", null)), "Solo", null, null));
        await host.Send(new ScheduleEntry(zone, first, null));
        await host.Send(new AddBreak(zone, "Pause", null));
        await host.Send(new ScheduleEntry(zone, silent, null));

        var items = SoundCheck.Build(await host.Query(new GetRunOrder(zone)), SoundCheck.DefaultSnippet);

        Assert.Equal(2, items.Count);
        Assert.Equal((entrance, TimeSpan.Zero, TimeSpan.FromSeconds(6)), (items[0].Track, items[0].From, items[0].To));
        Assert.Equal((program, TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(13)), (items[1].Track, items[1].From, items[1].To));
        Assert.Equal(("Fjordbyen", "Show · Program", 1), (items[1].Team, items[1].Title, items[1].Number));
    }
}

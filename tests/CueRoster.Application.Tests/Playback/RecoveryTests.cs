using CueRoster.Application.Events;
using CueRoster.Application.Persistence;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Application.Scheduling;
using CueRoster.Application.Teams;
using CueRoster.Application.Venues;
using CueRoster.Domain;

namespace CueRoster.Application.Tests.Playback;

/// <summary>Recovery points: kept while there are unsaved changes, and opened again after a crash.</summary>
public sealed class RecoveryTests
{
    private readonly TestHost _host = new();

    [Fact]
    public async Task Nothing_is_kept_without_unsaved_changes()
    {
        Assert.False(await _host.Send(new SaveRecoveryPoint()));
        Assert.Empty(_host.Recovery.Points);
    }

    [Fact]
    public async Task Changes_discarded_by_starting_a_new_event_are_not_offered_again()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        await _host.Send(new AddHall("Hall A"));
        await _host.Send(new SaveRecoveryPoint());

        await _host.Send(new CreateEvent("Høststevnet", null)); // after "Don't save"

        Assert.Empty(_host.Recovery.Points);
    }

    [Fact]
    public async Task A_crashed_show_is_recovered_unsaved_and_standing_on_the_same_line()
    {
        var evt = await _host.Send(new CreateEvent("Vårstevnet", null));
        var hall = await _host.Send(new AddHall("Hall A"));
        var zone = await _host.Send(new AddZone(hall, "Sone 1"));
        var team = await _host.Send(new RegisterTeam("Fjordbyen Drill", null));
        var first = await _host.Send(new AddEntry(team, "Åpning", null, null));
        var second = await _host.Send(new AddEntry(team, "Solo", null, null));
        await _host.Send(new AttachTrack(first, "Åpning", TestHost.Audio(60), null));
        await _host.Send(new AttachTrack(second, "Solo", TestHost.Audio(60), null));
        await _host.Send(new ScheduleEntry(zone, first, null));
        var secondItem = await _host.Send(new ScheduleEntry(zone, second, null));
        await _host.Send(new SelectPlaybackZone(zone));
        await _host.Send(new Go());                       // the opening plays; next up is the solo
        await _host.Send(new StopPlayback(TimeSpan.Zero));

        Assert.True(await _host.Send(new SaveRecoveryPoint()));

        // A fresh start on the same computer: same stores, new session and player.
        var restarted = new TestHost(_host.Recovery);
        var point = Assert.Single(await restarted.Query(new GetRecoveryPoints()));
        Assert.Equal("Vårstevnet", point.Event.Name);

        await restarted.Send(new RecoverEvent(evt));

        Assert.True(restarted.Session.HasUnsavedChanges);
        Assert.Equal(secondItem, (await restarted.Query(new GetPlaybackStatus())).NextItem);
    }

    [Fact]
    public async Task Closing_deliberately_throws_the_recovery_point_away()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        await _host.Send(new SaveRecoveryPoint());

        await _host.Send(new CloseEvent());

        Assert.Empty(_host.Recovery.Points);
    }
}

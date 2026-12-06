using CueRoster.Application.Display;
using CueRoster.Application.Events;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Application.Scheduling;
using CueRoster.Application.Teams;
using CueRoster.Application.Venues;
using CueRoster.Domain;

namespace CueRoster.Application.Tests;

/// <summary>A standby computer taking over a zone from the computer that ran it.</summary>
public sealed class StandbyTests
{
    private readonly TestHost _host = new();
    private ZoneId _zone;

    private async Task SetUp()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        _zone = await _host.Send(new AddZone(await _host.Send(new AddHall("Hall A")), "Sone 1"));
        foreach (var name in new[] { "Fjordbyen", "Sjøstjerna" })
        {
            var entry = await _host.Send(new AddEntry(await _host.Send(new RegisterTeam(name, null)), "Show", null, null));
            await _host.Send(new AttachTrack(entry, "Innmarsj", TestHost.Audio(20), null));
            await _host.Send(new AttachTrack(entry, "Program", TestHost.Audio(120), null));
            await _host.Send(new ScheduleEntry(_zone, entry, null));
        }

        await _host.Send(new SelectPlaybackZone(_zone));
    }

    /// <summary>Plays the first team's program track 30 s in, and reads the position the hall screen shares.</summary>
    private async Task<ShowPosition> PlaySecondTrack()
    {
        await _host.Send(new Go());
        await _host.Send(new Go());
        _host.Sound.Playing.Position = TimeSpan.FromSeconds(30);
        return (await _host.Query(new GetHallDisplay()))!.Position!;
    }

    [Fact]
    public async Task Taking_over_and_resuming_plays_the_same_track_from_where_it_was()
    {
        await SetUp();
        var position = await PlaySecondTrack();
        await _host.Send(new StopPlayback(TimeSpan.Zero));
        await _host.Send(new SelectPlaybackZone(null));          // as a fresh standby computer

        Assert.True(await _host.Send(new TakeOverZone(_zone, position, TimeSpan.FromSeconds(32))));

        var status = await _host.Query(new GetPlaybackStatus());
        Assert.Equal(("Fjordbyen", "Show · Program", PlaybackState.Playing), (status.Title, status.Detail, status.State));
        Assert.Equal(TimeSpan.FromSeconds(32), _host.Sound.Playing.Position);
    }

    [Fact]
    public async Task Taking_over_without_resuming_waits_for_GO_at_the_next_cue()
    {
        await SetUp();
        var position = await PlaySecondTrack();
        await _host.Send(new StopPlayback(TimeSpan.Zero));
        await _host.Send(new StepBack());
        await _host.Send(new StepBack());

        Assert.True(await _host.Send(new TakeOverZone(_zone, position, null)));

        var status = await _host.Query(new GetPlaybackStatus());
        Assert.Equal(PlaybackState.Idle, status.State);
        Assert.Equal((new ProgramItemId(position.NextItem!.Value), 0), (status.NextItem!.Value, status.NextTrackIndex));
    }

    [Fact]
    public async Task Another_event_cannot_be_taken_over()
    {
        await SetUp();
        var position = await PlaySecondTrack() with { Event = Guid.NewGuid() };

        Assert.False(await _host.Send(new TakeOverZone(_zone, position, null)));
    }
}

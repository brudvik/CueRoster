using System.Text;
using CueRoster.Application;
using CueRoster.Application.Auditing;
using CueRoster.Application.Events;
using CueRoster.Application.Messaging;
using CueRoster.Application.Persistence;
using CueRoster.Application.Queries;
using CueRoster.Application.Scheduling;
using CueRoster.Application.Session;
using CueRoster.Application.Teams;
using CueRoster.Application.Venues;
using CueRoster.Domain.Music;
using Microsoft.Extensions.DependencyInjection;

namespace CueRoster.Infrastructure.Tests;

/// <summary>Starting this year's event from last year's document.</summary>
public sealed class EventFromTemplateTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task Last_years_event_gives_the_halls_teams_and_music_but_a_fresh_log()
    {
        var path = await LastYearAsync();
        var pc = CreatePc("new-pc");

        var id = await pc.Dispatcher.SendAsync(new CreateEventFrom(path, "Spring 2028", new DateOnly(2028, 3, 11), KeepTeams: true));

        var evt = pc.Session.Current!;
        Assert.Equal(id, evt.Id);
        Assert.Equal("Spring 2028", evt.Name);
        Assert.Equal(new DateOnly(2028, 3, 11), evt.Date);
        Assert.Equal("Hall A", Assert.Single(evt.Halls).Name);
        Assert.Equal("Nordlys Drill", Assert.Single(evt.Teams).Name);
        Assert.False(evt.IsSetupLocked);
        Assert.True(pc.Session.HasUnsavedChanges);
        Assert.Null(pc.Session.FilePath);

        var zone = evt.Halls[0].Zones[0].Id;
        var track = Assert.Single((await pc.Dispatcher.QueryAsync(new GetRunOrder(zone))).Lines[0].Entry!.Tracks);
        Assert.NotNull(pc.Media.FindPath(track.ContentHash));

        // Only the creation itself is in the log, and it names the file, not the folder it was in.
        var log = Assert.Single(await pc.Dispatcher.QueryAsync(new GetChangeLog(null)));
        Assert.Equal(nameof(CreateEventFrom), log.Action);
        Assert.Contains("Spring 2027.cueroster", log.Details, StringComparison.Ordinal);
        Assert.DoesNotContain(Path.GetDirectoryName(path)!, log.Details.Replace(@"\\", @"\", StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Without_the_teams_the_floors_are_kept_and_the_program_is_empty()
    {
        var path = await LastYearAsync();
        var pc = CreatePc("new-pc");

        await pc.Dispatcher.SendAsync(new CreateEventFrom(path, "Autumn Cup", null, KeepTeams: false));

        var evt = pc.Session.Current!;
        Assert.Empty(evt.Teams);
        var zone = Assert.Single(Assert.Single(evt.Halls).Zones).Id;
        Assert.Empty((await pc.Dispatcher.QueryAsync(new GetRunOrder(zone))).Lines);
    }

    [Fact]
    public async Task The_earlier_event_and_its_file_are_left_as_they_were()
    {
        var path = await LastYearAsync();
        var before = await File.ReadAllBytesAsync(path);
        var pc = CreatePc("new-pc");
        await pc.Dispatcher.SendAsync(new CreateEventFrom(path, "Spring 2028", null, KeepTeams: true));
        var newId = pc.Session.Current!.Id;

        await pc.Dispatcher.SendAsync(new OpenEvent(path));

        Assert.Equal(before, await File.ReadAllBytesAsync(path));
        Assert.NotEqual(newId, pc.Session.Current!.Id);
        Assert.Equal("Spring Competition 2027", pc.Session.Current.Name);
    }

    /// <summary>Saves last year's event, locked for the show, with one team and its music.</summary>
    private async Task<string> LastYearAsync()
    {
        var pc = CreatePc("old-pc");
        var hash = await pc.Media.AddAsync(new MemoryStream(Encoding.UTF8.GetBytes("routine")), ".mp3", CancellationToken.None);
        await pc.Dispatcher.SendAsync(new CreateEvent("Spring Competition 2027", new DateOnly(2027, 3, 13)));
        var zone = await pc.Dispatcher.SendAsync(new AddZone(await pc.Dispatcher.SendAsync(new AddHall("Hall A")), "Floor 1"));
        var team = await pc.Dispatcher.SendAsync(new RegisterTeam("Nordlys Drill", "Nordlys DK"));
        var entry = await pc.Dispatcher.SendAsync(new AddEntry(team, "Show", "Junior", TimeSpan.FromMinutes(3)));
        await pc.Dispatcher.SendAsync(new AttachTrack(entry, "Routine", new AudioAsset(hash, "routine.mp3", TimeSpan.FromMinutes(2)), null));
        await pc.Dispatcher.SendAsync(new ScheduleEntry(zone, entry, null));
        await pc.Dispatcher.SendAsync(new LockSetup());
        var path = _temp.Combine("Spring 2027.cueroster");
        await pc.Dispatcher.SendAsync(new SaveEvent(path));
        return path;
    }

    private sealed record Pc(IDispatcher Dispatcher, IEventSession Session, IMediaStore Media);

    private Pc CreatePc(string name)
    {
        var services = new ServiceCollection()
            .AddCueRosterApplication()
            .AddCueRosterInfrastructure(_temp.Combine(name + "-media"), _temp.Combine(name + "-settings.json"), _temp.Combine(name + "-recovery"))
            .BuildServiceProvider();
        return new Pc(
            services.GetRequiredService<IDispatcher>(),
            services.GetRequiredService<IEventSession>(),
            services.GetRequiredService<IMediaStore>());
    }
}

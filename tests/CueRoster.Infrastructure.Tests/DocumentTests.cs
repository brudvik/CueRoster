using System.IO.Compression;
using System.Text;
using CueRoster.Application;
using CueRoster.Application.Events;
using CueRoster.Application.Messaging;
using CueRoster.Application.Persistence;
using CueRoster.Application.Queries;
using CueRoster.Application.Scheduling;
using CueRoster.Application.Session;
using CueRoster.Application.Teams;
using CueRoster.Application.Venues;
using CueRoster.Domain.Music;
using CueRoster.Infrastructure.Documents;
using Microsoft.Extensions.DependencyInjection;

namespace CueRoster.Infrastructure.Tests;

/// <summary>
/// Saving and opening <c>.cueroster</c> documents through the real commands,
/// including the hand-over from an organiser's PC to a volunteer's PC.
/// </summary>
public sealed class DocumentTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task Event_and_music_survive_the_trip_to_another_PC()
    {
        var organiser = CreatePc("organiser-media");
        var zone = await SetUpEventAsync(organiser, "routine music");
        var path = _temp.Combine("Spring.cueroster");

        var saved = await organiser.Dispatcher.SendAsync(new SaveEvent(path));

        var volunteer = CreatePc("volunteer-media");
        await volunteer.Dispatcher.SendAsync(new OpenEvent(path));

        Assert.Empty(saved.MissingAudio);
        var view = await volunteer.Dispatcher.QueryAsync(new GetRunOrder(zone));
        var track = Assert.Single(view.Lines[0].Entry!.Tracks);
        var musicPath = volunteer.Media.FindPath(track.ContentHash);
        Assert.NotNull(musicPath);
        Assert.Equal("routine music", await File.ReadAllTextAsync(musicPath));
        Assert.False(volunteer.Session.HasUnsavedChanges);
        Assert.Equal(path, volunteer.Session.FilePath);
    }

    [Fact]
    public async Task The_change_log_travels_with_the_document()
    {
        var organiser = CreatePc("organiser-media");
        await SetUpEventAsync(organiser, "music");
        var path = _temp.Combine("Spring.cueroster");
        var before = await organiser.Dispatcher.QueryAsync(new GetChangeLog(null));
        await organiser.Dispatcher.SendAsync(new SaveEvent(path));

        var volunteer = CreatePc("volunteer-media");
        await volunteer.Dispatcher.SendAsync(new OpenEvent(path));

        var after = await volunteer.Dispatcher.QueryAsync(new GetChangeLog(null));
        Assert.Equal(before, after);
    }

    [Fact]
    public async Task Save_without_path_uses_the_file_it_came_from()
    {
        var pc = CreatePc("media");
        await SetUpEventAsync(pc, "music");
        var path = _temp.Combine("Spring.cueroster");
        await pc.Dispatcher.SendAsync(new SaveEvent(path));
        await pc.Dispatcher.SendAsync(new RenameEvent("Spring Cup"));

        await pc.Dispatcher.SendAsync(new SaveEvent(null));

        var other = CreatePc("other-media");
        await other.Dispatcher.SendAsync(new OpenEvent(path));
        Assert.Equal("Spring Cup", other.Session.Current!.Name);
    }

    [Fact]
    public async Task A_new_event_needs_a_path_for_its_first_save()
    {
        var pc = CreatePc("media");
        await pc.Dispatcher.SendAsync(new CreateEvent("New", null));

        await Assert.ThrowsAsync<InvalidOperationException>(() => pc.Dispatcher.SendAsync(new SaveEvent(null)));
    }

    [Fact]
    public async Task Music_missing_on_this_PC_is_reported_but_does_not_block_saving()
    {
        var pc = CreatePc("media");
        await pc.Dispatcher.SendAsync(new CreateEvent("Event", null));
        var team = await pc.Dispatcher.SendAsync(new RegisterTeam("Kystlaget", null));
        var entry = await pc.Dispatcher.SendAsync(new AddEntry(team, "Duo", null, null));
        var unknown = new AudioAsset(new string('a', 64), "lost.mp3", TimeSpan.FromMinutes(2));
        await pc.Dispatcher.SendAsync(new AttachTrack(entry, "Routine", unknown, null));

        var result = await pc.Dispatcher.SendAsync(new SaveEvent(_temp.Combine("e.cueroster")));

        Assert.Equal([unknown.ContentHash], result.MissingAudio);
        Assert.True(File.Exists(result.Path));
    }

    [Fact]
    public async Task A_file_that_is_not_a_document_is_rejected_clearly()
    {
        var pc = CreatePc("media");
        var path = _temp.WriteFile("notes.cueroster", "just text");

        await Assert.ThrowsAsync<EventDocumentException>(() => pc.Dispatcher.SendAsync(new OpenEvent(path)));
        Assert.Null(pc.Session.Current);
    }

    [Fact]
    public async Task Damaged_music_inside_a_document_is_detected()
    {
        var pc = CreatePc("media");
        await SetUpEventAsync(pc, "original music");
        var path = _temp.Combine("Spring.cueroster");
        await pc.Dispatcher.SendAsync(new SaveEvent(path));
        ReplaceMediaContent(path, "tampered");

        var other = CreatePc("other-media");

        var error = await Assert.ThrowsAsync<EventDocumentException>(() => other.Dispatcher.SendAsync(new OpenEvent(path)));
        Assert.Contains("damaged", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_document_from_a_newer_version_is_refused()
    {
        var pc = CreatePc("media");
        await SetUpEventAsync(pc, "music");
        var path = _temp.Combine("Spring.cueroster");
        await pc.Dispatcher.SendAsync(new SaveEvent(path));
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Update))
        {
            zip.GetEntry(DocumentFormat.ManifestEntry)!.Delete();
            using var writer = new StreamWriter(zip.CreateEntry(DocumentFormat.ManifestEntry).Open());
            writer.Write("""{"format":"cueroster","formatVersion":99,"application":"CueRoster 9.0","savedAt":"2030-01-01T00:00:00Z"}""");
        }

        var error = await Assert.ThrowsAsync<EventDocumentException>(() => pc.Dispatcher.SendAsync(new OpenEvent(path)));
        Assert.Contains("newer", error.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Music_the_event_does_not_use_is_not_extracted()
    {
        var pc = CreatePc("media");
        await SetUpEventAsync(pc, "music");
        var path = _temp.Combine("Spring.cueroster");
        await pc.Dispatcher.SendAsync(new SaveEvent(path));
        var stray = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes("stray")));
        using (var zip = ZipFile.Open(path, ZipArchiveMode.Update))
        {
            using var writer = new StreamWriter(zip.CreateEntry(DocumentFormat.MediaFolder + stray + ".mp3").Open());
            writer.Write("stray");
        }

        var other = CreatePc("other-media");
        await other.Dispatcher.SendAsync(new OpenEvent(path));

        Assert.False(other.Media.Contains(stray));
    }

    private sealed record Pc(IDispatcher Dispatcher, IEventSession Session, IMediaStore Media);

    /// <summary>A separate "computer": its own services and its own media folder.</summary>
    private Pc CreatePc(string mediaFolder)
    {
        var services = new ServiceCollection()
            .AddCueRosterApplication()
            .AddCueRosterInfrastructure(_temp.Combine(mediaFolder))
            .BuildServiceProvider();
        return new Pc(
            services.GetRequiredService<IDispatcher>(),
            services.GetRequiredService<IEventSession>(),
            services.GetRequiredService<IMediaStore>());
    }

    /// <summary>An event with one zone and one scheduled entry whose music has the given content.</summary>
    private static async Task<Domain.ZoneId> SetUpEventAsync(Pc pc, string musicContent)
    {
        var hash = await pc.Media.AddAsync(new MemoryStream(Encoding.UTF8.GetBytes(musicContent)), ".mp3", CancellationToken.None);
        await pc.Dispatcher.SendAsync(new CreateEvent("Spring Competition 2027", new DateOnly(2027, 3, 13)));
        var zone = await pc.Dispatcher.SendAsync(new AddZone(await pc.Dispatcher.SendAsync(new AddHall("Hall A")), "Zone 1"));
        var team = await pc.Dispatcher.SendAsync(new RegisterTeam("Nordlys Drill", null));
        var entry = await pc.Dispatcher.SendAsync(new AddEntry(team, "Solo", null, TimeSpan.FromMinutes(3)));
        await pc.Dispatcher.SendAsync(new AttachTrack(entry, "Routine", new AudioAsset(hash, "routine.mp3", TimeSpan.FromMinutes(2)), null));
        await pc.Dispatcher.SendAsync(new ScheduleEntry(zone, entry, null));
        return zone;
    }

    /// <summary>Overwrites the content of the music file inside a saved document, keeping its name.</summary>
    private static void ReplaceMediaContent(string documentPath, string newContent)
    {
        using var zip = ZipFile.Open(documentPath, ZipArchiveMode.Update);
        var entry = zip.Entries.Single(e => e.FullName.StartsWith(DocumentFormat.MediaFolder, StringComparison.Ordinal));
        var name = entry.FullName;
        entry.Delete();
        using var writer = new StreamWriter(zip.CreateEntry(name).Open());
        writer.Write(newContent);
    }
}

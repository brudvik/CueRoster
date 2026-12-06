using CueRoster.Application.Events;
using CueRoster.Application.Import;
using CueRoster.Application.Teams;
using CueRoster.Domain;

namespace CueRoster.Application.Tests.Import;

/// <summary>Adding a registration list to the event.</summary>
public sealed class ImportEntriesTests
{
    private readonly TestHost _host = new();

    private static EntryToImport Row(string team, string entry, bool music = false) =>
        new(new EntryRow(team, null, entry, null, TimeSpan.FromMinutes(2), null), music ? TestHost.Audio(100) : null);

    [Fact]
    public async Task Teams_are_reused_entries_added_and_a_second_import_adds_nothing()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        await _host.Send(new RegisterTeam("Fjordbyen Drill", null));
        IReadOnlyList<EntryToImport> list = [Row("fjordbyen drill", "Åpning", music: true), Row("Bølgen", "Solo"), Row("Bølgen", "Duo")];

        var first = await _host.Send(new ImportEntries(list));
        var second = await _host.Send(new ImportEntries(list));

        Assert.Equal(new ImportSummary(1, 3, 1, 0), first);
        Assert.Equal(new ImportSummary(0, 0, 0, 3), second);
        Assert.Equal(2, _host.Session.RequireCurrent().Teams.Count);
    }

    [Fact]
    public async Task A_bad_row_leaves_the_event_unchanged()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        IReadOnlyList<EntryToImport> list = [Row("Bølgen", "Solo"), Row("Bølgen", new string('x', 500))];

        await Assert.ThrowsAsync<DomainException>(() => _host.Send(new ImportEntries(list)));

        Assert.Empty(_host.Session.RequireCurrent().Teams);
    }
}

/// <summary>Finding each entry's music in a folder.</summary>
public sealed class MusicMatcherTests
{
    [Fact]
    public void Files_are_found_by_the_named_file_or_by_team_and_entry()
    {
        string[] files = ["/m/åpning.mp3", "/m/Bølgen - Solo.m4a", "/m/Bølgen - Duo.mp3", "/m/Bølgen - Duo (kort).mp3"];
        EntryRow[] rows =
        [
            new("Fjordbyen", null, "Åpning", null, null, "ÅPNING.MP3"),
            new("Bølgen", null, "Solo", null, null, null),
            new("Bølgen", null, "Duo", null, null, null),
            new("Fjordbyen", null, "Ute", null, null, "../../hemmelig.mp3"),
        ];

        var matches = MusicMatcher.Match(rows, files);

        Assert.Equal(["/m/åpning.mp3", "/m/Bølgen - Solo.m4a", null, null], matches);
    }
}

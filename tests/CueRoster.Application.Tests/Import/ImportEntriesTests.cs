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
    public async Task Entries_go_into_the_program_given_in_order_but_one_already_placed_stays()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        var zone = await _host.Send(new Venues.AddZone(await _host.Send(new Venues.AddHall("Hall")), "Gulv 1"));
        var other = await _host.Send(new Venues.AddZone(_host.Session.RequireCurrent().Halls[0].Id, "Gulv 2"));
        await _host.Send(new ImportEntries([Row("Bølgen", "Solo")]));
        var solo = _host.Session.RequireCurrent().Teams[0].Entries[0].Id;
        await _host.Send(new Scheduling.ScheduleEntry(other, solo, null));    // placed by hand

        var summary = await _host.Send(new ImportEntries(
            [Row("Fjordbyen", "Åpning") with { Zone = zone }, Row("Bølgen", "Solo") with { Zone = zone }, Row("Bølgen", "Duo") with { Zone = zone }]));

        Assert.Equal(2, summary.EntriesScheduled);
        var evt = _host.Session.RequireCurrent();
        Assert.Equal(["Åpning", "Duo"], evt.GetRunOrder(zone).Items.Select(i => evt.GetEntry(i.EntryId!.Value).Title));
        Assert.Equal(other, evt.FindScheduledZone(solo));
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

/// <summary>Where imported entries go in the programs, and in which order.</summary>
public sealed class ImportPlannerTests
{
    private static readonly ZoneId Floor1 = ZoneId.New();
    private static readonly ZoneId Floor2 = ZoneId.New();
    private static readonly ImportZone[] Zones = [new(Floor1, "Gulv 1"), new(Floor2, "Gulv 2")];

    private static EntryRow Row(string entry, int? order = null, string? zone = null) =>
        new("Lag", null, entry, null, null, null, order, zone);

    [Fact]
    public void Without_start_numbers_the_list_order_is_kept_and_the_fallback_zone_used()
    {
        var plan = ImportPlanner.Plan([Row("A"), Row("B"), Row("C")], Zones, Floor1);

        Assert.Equal([(0, Floor1), (1, Floor1), (2, Floor1)], plan.Select(p => (p.Row, p.Zone!.Value)));
    }

    [Fact]
    public void Start_numbers_set_the_order_and_rows_without_one_come_last()
    {
        var plan = ImportPlanner.Plan([Row("A", 3), Row("B"), Row("C", 1), Row("D", 2)], Zones, Floor1);

        Assert.Equal([2, 3, 0, 1], plan.Select(p => p.Row));
    }

    [Fact]
    public void A_floor_is_found_by_name_or_number_and_an_unknown_one_falls_back()
    {
        Assert.Equal(Floor2, ImportPlanner.FindZone("gulv 2", Zones));
        Assert.Equal(Floor2, ImportPlanner.FindZone("2", Zones));
        Assert.Null(ImportPlanner.FindZone("Hall B", Zones));

        var plan = ImportPlanner.Plan([Row("A", zone: "2"), Row("B", zone: "Hall B")], Zones, Floor1);
        Assert.Equal([Floor2, Floor1], plan.Select(p => p.Zone!.Value));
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

    [Fact]
    public void A_named_file_without_its_extension_is_found_when_only_one_fits()
    {
        string[] files = ["/m/Solo.mp3", "/m/Duo.mp3", "/m/Duo.wav"];
        EntryRow[] rows =
        [
            new("Bølgen", null, "Solo", null, null, "solo"),
            new("Bølgen", null, "Duo", null, null, "Duo"),       // two files fit: none is guessed
        ];

        Assert.Equal(["/m/Solo.mp3", null], MusicMatcher.Match(rows, files));
    }
}

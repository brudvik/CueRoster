namespace CueRoster.Domain.Tests;

/// <summary>Teams, entries, tracks, trimming and maximum time.</summary>
public sealed class TeamAndEntryTests
{
    private readonly CompetitionEvent _evt = CompetitionEvent.Create("Event");

    [Fact]
    public void Team_names_must_be_unique()
    {
        _evt.RegisterTeam("Nordlys Drill");

        var error = Assert.Throws<DomainException>(() => _evt.RegisterTeam("NORDLYS DRILL"));

        Assert.Equal(DomainErrorCode.DuplicateName, error.Code);
    }

    [Fact]
    public void Blank_club_and_category_are_stored_as_null()
    {
        var team = _evt.RegisterTeam("Kystlaget", club: "  ");
        var entry = _evt.AddEntry(team, "Duo", category: "");

        Assert.Null(_evt.GetTeam(team).Club);
        Assert.Null(_evt.GetEntry(entry).Category);
    }

    [Fact]
    public void Entry_total_is_the_sum_of_its_tracks()
    {
        var entry = _evt.AddEntry(_evt.RegisterTeam("Nordlys Drill"), "Squad routine");
        _evt.AttachTrack(entry, "Entrance", TestAudio.Asset(38));
        _evt.AttachTrack(entry, "Routine", TestAudio.Asset(212));
        _evt.AttachTrack(entry, "Exit", TestAudio.Asset(24));

        Assert.Equal(TimeSpan.FromSeconds(274), _evt.GetEntry(entry).TotalDuration);
    }

    [Fact]
    public void Entry_over_its_max_time_reports_the_overrun()
    {
        var entry = _evt.AddEntry(
            _evt.RegisterTeam("Fjordbyen Drillkorps"), "Squad senior", maxDuration: TimeSpan.FromSeconds(270));
        _evt.AttachTrack(entry, "Entrance", TestAudio.Asset(31));
        _evt.AttachTrack(entry, "Routine", TestAudio.Asset(238));
        _evt.AttachTrack(entry, "Exit", TestAudio.Asset(27));

        var model = _evt.GetEntry(entry);
        Assert.True(model.IsOverMaxDuration);
        Assert.Equal(TimeSpan.FromSeconds(26), model.Overrun);
    }

    [Fact]
    public void Entry_without_max_time_is_never_over()
    {
        var entry = _evt.AddEntry(_evt.RegisterTeam("Kystlaget"), "Duo");
        _evt.AttachTrack(entry, "Routine", TestAudio.Asset(600));

        Assert.False(_evt.GetEntry(entry).IsOverMaxDuration);
        Assert.Null(_evt.GetEntry(entry).Overrun);
    }

    [Fact]
    public void Max_time_must_be_positive()
    {
        var team = _evt.RegisterTeam("Solsiden Twirl");

        var error = Assert.Throws<DomainException>(() => _evt.AddEntry(team, "Solo", maxDuration: TimeSpan.Zero));

        Assert.Equal(DomainErrorCode.InvalidDuration, error.Code);
    }

    [Fact]
    public void Trimming_shortens_the_effective_duration()
    {
        var entry = _evt.AddEntry(_evt.RegisterTeam("Nordlys Drill"), "Solo");
        var track = _evt.AttachTrack(entry, "Routine", TestAudio.Asset(180));

        _evt.TrimTrack(entry, track, TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(150));

        Assert.Equal(TimeSpan.FromSeconds(145), _evt.GetEntry(entry).TotalDuration);
    }

    [Theory]
    [InlineData(-1, 100)]
    [InlineData(10, 181)]
    [InlineData(100, 100)]
    [InlineData(120, 60)]
    public void Invalid_trim_points_are_rejected_and_nothing_changes(double start, double end)
    {
        var entry = _evt.AddEntry(_evt.RegisterTeam("Nordlys Drill"), "Solo");
        var track = _evt.AttachTrack(entry, "Routine", TestAudio.Asset(180));

        var error = Assert.Throws<DomainException>(
            () => _evt.TrimTrack(entry, track, TimeSpan.FromSeconds(start), TimeSpan.FromSeconds(end)));

        Assert.Equal(DomainErrorCode.InvalidTrim, error.Code);
        Assert.Equal(TimeSpan.FromSeconds(180), _evt.GetEntry(entry).TotalDuration);
    }

    [Fact]
    public void Tracks_can_be_inserted_and_moved()
    {
        var entry = _evt.AddEntry(_evt.RegisterTeam("Nordlys Drill"), "Squad");
        var routine = _evt.AttachTrack(entry, "Routine", TestAudio.Asset(200));
        var entrance = _evt.AttachTrack(entry, "Entrance", TestAudio.Asset(30), index: 0);
        var exit = _evt.AttachTrack(entry, "Exit", TestAudio.Asset(20));

        _evt.MoveTrack(entry, exit, 0);

        Assert.Equal([exit, entrance, routine], _evt.GetEntry(entry).Tracks.Select(track => track.Id));
    }

    [Fact]
    public void Moving_a_track_outside_the_list_is_rejected()
    {
        var entry = _evt.AddEntry(_evt.RegisterTeam("Nordlys Drill"), "Squad");
        var track = _evt.AttachTrack(entry, "Routine", TestAudio.Asset(200));

        var error = Assert.Throws<DomainException>(() => _evt.MoveTrack(entry, track, 1));

        Assert.Equal(DomainErrorCode.IndexOutOfRange, error.Code);
    }

    [Fact]
    public void Removing_a_team_removes_its_entries_from_the_run_order()
    {
        var zone = _evt.AddZone(_evt.AddHall("Hall A"), "Zone 1");
        var team = _evt.RegisterTeam("Nordlys Drill");
        _evt.ScheduleEntry(zone, _evt.AddEntry(team, "Squad"));
        _evt.ScheduleEntry(zone, _evt.AddEntry(team, "Solo"));
        _evt.AddBreak(zone, "Lunch");

        _evt.RemoveTeam(team);

        Assert.Empty(_evt.Teams);
        Assert.Single(_evt.GetRunOrder(zone).Items);
    }

    [Fact]
    public void Removing_an_entry_removes_it_from_the_run_order()
    {
        var zone = _evt.AddZone(_evt.AddHall("Hall A"), "Zone 1");
        var entry = _evt.AddEntry(_evt.RegisterTeam("Nordlys Drill"), "Squad");
        _evt.ScheduleEntry(zone, entry);

        _evt.RemoveEntry(entry);

        Assert.Empty(_evt.GetRunOrder(zone).Items);
    }
}

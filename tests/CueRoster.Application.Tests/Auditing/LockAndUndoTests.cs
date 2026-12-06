using CueRoster.Application.Auditing;
using CueRoster.Application.Events;
using CueRoster.Application.Playback;
using CueRoster.Application.Scheduling;
using CueRoster.Application.Teams;
using CueRoster.Application.Venues;
using CueRoster.Domain;

namespace CueRoster.Application.Tests.Auditing;

/// <summary>The setup lock for the show, undo and redo, and the playing line.</summary>
public sealed class LockAndUndoTests
{
    private readonly TestHost _host = new();
    private ZoneId _zone;
    private EntryId _solo;

    private async Task SetUp()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        var hall = await _host.Send(new AddHall("Hall A"));
        _zone = await _host.Send(new AddZone(hall, "Sone 1"));
        var team = await _host.Send(new RegisterTeam("Fjordbyen Drill", null));
        _solo = await _host.Send(new AddEntry(team, "Solo", null, null));
        await _host.Send(new AttachTrack(_solo, "Solo", TestHost.Audio(70), null));
    }

    private IReadOnlyList<string> Log() =>
        [.. _host.Session.RequireCurrent().ChangeLog.Entries.Select(e => e.Action)];

    [Fact]
    public async Task A_locked_setup_refuses_setup_changes_but_not_the_program()
    {
        await SetUp();
        await _host.Send(new LockSetup());

        var error = await Assert.ThrowsAsync<DomainException>(() => _host.Send(new RegisterTeam("Nytt lag", null)));
        Assert.Equal(DomainErrorCode.SetupLocked, error.Code);
        Assert.DoesNotContain("Nytt lag", _host.Session.RequireCurrent().Teams.Select(t => t.Name));

        await _host.Send(new ScheduleEntry(_zone, _solo, null));
        await _host.Send(new UnlockSetup());
        await _host.Send(new RegisterTeam("Nytt lag", null));

        Assert.Equal(["LockSetup", "ScheduleEntry", "UnlockSetup", "RegisterTeam"], Log().TakeLast(4));
    }

    [Fact]
    public async Task The_lock_is_saved_with_the_event()
    {
        await SetUp();
        await _host.Send(new LockSetup());

        var restored = CompetitionEvent.FromSnapshot(_host.Session.RequireCurrent().ToSnapshot());

        Assert.True(restored.IsSetupLocked);
    }

    [Fact]
    public async Task Undo_and_redo_put_the_content_back_and_are_logged()
    {
        await SetUp();
        await _host.Send(new ScheduleEntry(_zone, _solo, null));
        var evt = _host.Session.RequireCurrent();

        Assert.Equal("ScheduleEntry", await _host.Send(new Undo()));
        Assert.Empty(evt.GetRunOrder(_zone).Items);
        Assert.Equal("ScheduleEntry", (await _host.Query(new GetUndoState())).RedoAction);

        Assert.Equal("ScheduleEntry", await _host.Send(new Redo()));
        Assert.Single(evt.GetRunOrder(_zone).Items);
        Assert.Equal(["ScheduleEntry", "Undo", "Redo"], Log().TakeLast(3));
    }

    [Fact]
    public async Task A_new_change_clears_redo()
    {
        await SetUp();
        await _host.Send(new AddBreak(_zone, "Pause", null));
        await _host.Send(new Undo());

        await _host.Send(new AddBreak(_zone, "Lunsj", null));

        Assert.Null((await _host.Query(new GetUndoState())).RedoAction);
    }

    [Fact]
    public async Task Undo_of_a_setup_change_is_refused_while_locked()
    {
        await SetUp();
        await _host.Send(new LockSetup());

        var error = await Assert.ThrowsAsync<DomainException>(() => _host.Send(new Undo()));

        Assert.Equal(DomainErrorCode.SetupLocked, error.Code);
        Assert.True(_host.Session.RequireCurrent().IsSetupLocked);
    }

    [Fact]
    public async Task Nothing_to_undo_after_creating_an_event()
    {
        await _host.Send(new CreateEvent("Tomt", null));

        var error = await Assert.ThrowsAsync<DomainException>(() => _host.Send(new Undo()));

        Assert.Equal(DomainErrorCode.NothingToUndo, error.Code);
    }

    [Fact]
    public async Task The_playing_line_cannot_be_removed()
    {
        await SetUp();
        var item = await _host.Send(new ScheduleEntry(_zone, _solo, null));
        await _host.Send(new SelectPlaybackZone(_zone));
        await _host.Send(new Go());

        var error = await Assert.ThrowsAsync<DomainException>(() => _host.Send(new RemoveProgramItem(_zone, item)));

        Assert.Equal(DomainErrorCode.ItemIsPlaying, error.Code);
    }
}

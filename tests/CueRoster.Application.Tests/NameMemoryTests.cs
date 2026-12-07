using CueRoster.Application.Events;
using CueRoster.Application.Settings;
using CueRoster.Application.Teams;
using CueRoster.Application.Venues;

namespace CueRoster.Application.Tests;

/// <summary>Names this computer remembers for suggestions.</summary>
public sealed class NameMemoryTests
{
    private readonly TestHost _host = new();

    [Fact]
    public async Task The_open_events_names_come_first_and_older_ones_are_kept_once()
    {
        _host.Names.Save(new RememberedNames(["Polaris", "nordlys drill"], ["Old Club"], ["Old Arena"], ["Mini"]));
        await _host.Send(new CreateEvent("Spring", null));
        await _host.Send(new AddHall("Elvebyen Arena"));
        var team = await _host.Send(new RegisterTeam("Nordlys Drill", "Nordlys DK"));
        await _host.Send(new AddEntry(team, "Show", "Junior team", null));
        await _host.Send(new RegisterTeam("Solo Sara", null));

        await _host.Send(new RememberEventNames());
        var names = await _host.Dispatcher.QueryAsync(new GetRememberedNames());

        Assert.Equal(["Nordlys Drill", "Solo Sara", "Polaris"], names.Teams);
        Assert.Equal(["Nordlys DK", "Old Club"], names.Clubs);
        Assert.Equal(["Elvebyen Arena", "Old Arena"], names.Halls);
        Assert.Equal(["Junior team", "Mini"], names.Categories);
    }

    [Fact]
    public async Task Forgetting_clears_every_name()
    {
        _host.Names.Save(new RememberedNames(["Polaris"], ["Club"], ["Arena"], ["Mini"]));

        await _host.Send(new ForgetRememberedNames());

        Assert.True((await _host.Dispatcher.QueryAsync(new GetRememberedNames())).IsEmpty);
    }

    [Fact]
    public void A_long_memory_forgets_the_oldest_names()
    {
        var older = Enumerable.Range(0, RememberedNames.MaxPerKind).Select(i => $"Team {i}");

        var merged = RememberedNames.Merge(["New team", " ", null], older);

        Assert.Equal(RememberedNames.MaxPerKind, merged.Count);
        Assert.Equal("New team", merged[0]);
        Assert.DoesNotContain($"Team {RememberedNames.MaxPerKind - 1}", merged);
    }
}

/// <summary>Remembered names kept in memory for tests.</summary>
internal sealed class MemoryNameStore : INameMemoryStore
{
    private RememberedNames _names = RememberedNames.None;

    public RememberedNames Load() => _names;

    public void Save(RememberedNames names) => _names = names;
}

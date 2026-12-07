using CueRoster.Application;
using CueRoster.Application.Events;
using CueRoster.Application.Messaging;
using CueRoster.Application.Persistence;
using CueRoster.Application.Queries;
using CueRoster.Application.Session;
using CueRoster.Application.Venues;
using CueRoster.Domain;
using Microsoft.Extensions.DependencyInjection;

namespace CueRoster.Infrastructure.Tests;

/// <summary>Bringing a floor's change log back from its zone package.</summary>
public sealed class ZonePackageMergeTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task The_floors_new_lines_come_back_in_time_order_once()
    {
        var organiser = CreatePc("organiser");
        var zone = await NewEventAsync(organiser);
        var package = _temp.Combine("Floor B.cueroster");
        await organiser.Dispatcher.SendAsync(new SaveZonePackage(zone, package));

        var floor = CreatePc("floor");
        await floor.Dispatcher.SendAsync(new OpenEvent(package));
        await floor.Dispatcher.SendAsync(new SetOperator("Kari", zone));
        await floor.Dispatcher.SendAsync(new SaveEvent(null));
        await organiser.Dispatcher.SendAsync(new RenameEvent("Spring Cup"));  // the organiser goes on meanwhile

        var first = await organiser.Dispatcher.SendAsync(new MergeZonePackage(package));
        var again = await organiser.Dispatcher.SendAsync(new MergeZonePackage(package));

        Assert.Equal(1, first.Added);
        Assert.Equal("Floor B", first.Zone);
        Assert.Equal(0, again.Added);
        var log = await organiser.Dispatcher.QueryAsync(new GetChangeLog(null));
        Assert.Single(log, l => l.Action == nameof(SetOperator) && l.Operator == "Kari");
        Assert.Equal(log.OrderBy(l => l.Timestamp).ToList(), log);
        var folder = Path.GetDirectoryName(package)!;
        var merge = log.First(l => l.Action == nameof(MergeZonePackage));
        Assert.DoesNotContain(folder, merge.Details.Replace(@"\\", @"\", StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task The_floors_log_comes_back_but_never_its_changes_to_the_plan()
    {
        var organiser = CreatePc("organiser");
        var zone = await NewEventAsync(organiser);
        var package = _temp.Combine("Floor B.cueroster");
        await organiser.Dispatcher.SendAsync(new SaveZonePackage(zone, package));

        // A change made on the floor shows in the organiser's log, but the
        // organiser's event keeps its own name.
        var floor = CreatePc("floor");
        await floor.Dispatcher.SendAsync(new OpenEvent(package));
        await floor.Dispatcher.SendAsync(new SetOperator("Kari", zone));
        await floor.Dispatcher.SendAsync(new RenameEvent("Renamed on a floor"));
        await floor.Dispatcher.SendAsync(new SaveEvent(null));

        var result = await organiser.Dispatcher.SendAsync(new MergeZonePackage(package));

        Assert.Equal(2, result.Added);
        var log = await organiser.Dispatcher.QueryAsync(new GetChangeLog(null));
        Assert.Contains(log, l => l.Action == nameof(RenameEvent) && l.Zone == zone);
        Assert.Equal("Spring Competition 2027", organiser.Session.Current!.Name);
    }

    [Fact]
    public async Task A_package_from_another_event_is_refused()
    {
        var other = CreatePc("other");
        var otherZone = await NewEventAsync(other);
        var package = _temp.Combine("Other.cueroster");
        await other.Dispatcher.SendAsync(new SaveZonePackage(otherZone, package));
        var organiser = CreatePc("organiser");
        await NewEventAsync(organiser);
        var before = await organiser.Dispatcher.QueryAsync(new GetChangeLog(null));

        var refused = await Assert.ThrowsAsync<DomainException>(() => organiser.Dispatcher.SendAsync(new MergeZonePackage(package)));

        Assert.Equal(DomainErrorCode.OtherEvent, refused.Code);
        Assert.Equal(before, await organiser.Dispatcher.QueryAsync(new GetChangeLog(null)));
    }

    private static async Task<ZoneId> NewEventAsync(Pc pc)
    {
        await pc.Dispatcher.SendAsync(new CreateEvent("Spring Competition 2027", null));
        var hall = await pc.Dispatcher.SendAsync(new AddHall("Hall A"));
        await pc.Dispatcher.SendAsync(new AddZone(hall, "Floor A"));
        return await pc.Dispatcher.SendAsync(new AddZone(hall, "Floor B"));
    }

    private sealed record Pc(IDispatcher Dispatcher, IEventSession Session);

    private Pc CreatePc(string name)
    {
        var services = new ServiceCollection()
            .AddCueRosterApplication()
            .AddCueRosterInfrastructure(_temp.Combine(name + "-media"), _temp.Combine(name + "-settings.json"), _temp.Combine(name + "-recovery"))
            .BuildServiceProvider();
        return new Pc(services.GetRequiredService<IDispatcher>(), services.GetRequiredService<IEventSession>());
    }
}

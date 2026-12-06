using CueRoster.Application.Auditing;
using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Domain;

namespace CueRoster.Application.Venues;

/// <summary>Adds a hall to the open event.</summary>
/// <param name="Name">The hall name; unique within the event.</param>
public sealed record AddHall(string Name) : ICommand<HallId>, ISetupChange;

/// <summary>Renames a hall.</summary>
/// <param name="Hall">The hall.</param>
/// <param name="Name">The new name.</param>
public sealed record RenameHall(HallId Hall, string Name) : ICommand<Unit>, ISetupChange;

/// <summary>Removes a hall with its zones and their run orders.</summary>
/// <param name="Hall">The hall.</param>
public sealed record RemoveHall(HallId Hall) : ICommand<Unit>, ISetupChange;

/// <summary>Adds a zone, with an empty run order, to a hall.</summary>
/// <param name="Hall">The hall.</param>
/// <param name="Name">The zone name; unique within the hall.</param>
public sealed record AddZone(HallId Hall, string Name) : ICommand<ZoneId>, ISetupChange;

/// <summary>Renames a zone.</summary>
/// <param name="Zone">The zone.</param>
/// <param name="Name">The new name.</param>
public sealed record RenameZone(ZoneId Zone, string Name) : ICommand<Unit>, ISetupChange;

/// <summary>Removes a zone and its run order. Its entries stay registered.</summary>
/// <param name="Zone">The zone.</param>
public sealed record RemoveZone(ZoneId Zone) : ICommand<Unit>, ISetupChange;

/// <summary>Handles <see cref="AddHall"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class AddHallHandler(IEventSession session) : EventCommandHandler<AddHall, HallId>(session)
{
    /// <inheritdoc />
    protected override HallId Execute(CompetitionEvent evt, AddHall command) => evt.AddHall(command.Name);
}

/// <summary>Handles <see cref="RenameHall"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class RenameHallHandler(IEventSession session) : EventCommandHandler<RenameHall, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, RenameHall command)
    {
        evt.RenameHall(command.Hall, command.Name);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="RemoveHall"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class RemoveHallHandler(IEventSession session) : EventCommandHandler<RemoveHall, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, RemoveHall command)
    {
        evt.RemoveHall(command.Hall);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="AddZone"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class AddZoneHandler(IEventSession session) : EventCommandHandler<AddZone, ZoneId>(session)
{
    /// <inheritdoc />
    protected override ZoneId Execute(CompetitionEvent evt, AddZone command) =>
        evt.AddZone(command.Hall, command.Name);
}

/// <summary>Handles <see cref="RenameZone"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class RenameZoneHandler(IEventSession session) : EventCommandHandler<RenameZone, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, RenameZone command)
    {
        evt.RenameZone(command.Zone, command.Name);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="RemoveZone"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class RemoveZoneHandler(IEventSession session) : EventCommandHandler<RemoveZone, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, RemoveZone command)
    {
        evt.RemoveZone(command.Zone);
        return Unit.Value;
    }
}

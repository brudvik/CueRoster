using CueRoster.Application.Auditing;
using CueRoster.Application.Messaging;
using CueRoster.Application.Persistence;
using CueRoster.Application.Session;
using CueRoster.Domain;

namespace CueRoster.Application.Events;

/// <summary>Creates a new, empty event and opens it, replacing any open event.</summary>
/// <param name="Name">The event name.</param>
/// <param name="Date">The (first) day of the event, if known.</param>
public sealed record CreateEvent(string Name, DateOnly? Date) : ICommand<EventId>, IEventChange;

/// <summary>Renames the open event.</summary>
/// <param name="Name">The new name.</param>
public sealed record RenameEvent(string Name) : ICommand<Unit>, ISetupChange;

/// <summary>Sets or clears the date of the open event.</summary>
/// <param name="Date">The new date, or <see langword="null"/> if not decided.</param>
public sealed record SetEventDate(DateOnly? Date) : ICommand<Unit>, ISetupChange;

/// <summary>
/// Records who is operating and which zone this PC runs. Logged, so the change
/// log shows who was at the controls when. Quiet: it does not by itself make
/// the event unsaved.
/// </summary>
/// <param name="Name">The operator's name.</param>
/// <param name="Zone">The zone this PC runs, or <see langword="null"/> while setting up.</param>
public sealed record SetOperator(string Name, ZoneId? Zone) : ICommand<Unit>, IQuietChange;

/// <summary>Handles <see cref="CreateEvent"/>.</summary>
/// <param name="session">The session the new event is opened in.</param>
/// <param name="recovery">The replaced event's recovery point is removed: the user saved or discarded it.</param>
public sealed class CreateEventCommandHandler(IEventSession session, IRecoveryStore recovery) : ICommandHandler<CreateEvent, EventId>
{
    /// <inheritdoc />
    public Task<EventId> HandleAsync(CreateEvent command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var evt = CompetitionEvent.Create(command.Name, command.Date);
        var replaced = session.Current;
        session.Open(evt, filePath: null);
        if (replaced is not null)
        {
            recovery.Delete(replaced.Id);
        }

        return Task.FromResult(evt.Id);
    }
}

/// <summary>Handles <see cref="RenameEvent"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class RenameEventCommandHandler(IEventSession session) : EventCommandHandler<RenameEvent, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, RenameEvent command)
    {
        evt.Rename(command.Name);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="SetEventDate"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class SetEventDateHandler(IEventSession session) : EventCommandHandler<SetEventDate, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, SetEventDate command)
    {
        evt.SetDate(command.Date);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="SetOperator"/>.</summary>
/// <param name="session">The session holding the open event and operator.</param>
public sealed class SetOperatorHandler(IEventSession session) : EventCommandHandler<SetOperator, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, SetOperator command)
    {
        // The zone must exist in this event; the name follows the usual name rules.
        if (command.Zone is { } zone)
        {
            evt.GetZone(zone);
        }

        Session.SetOperator(Session.CurrentOperator with { Name = Guard.Name(command.Name, "Operator"), Zone = command.Zone });
        return Unit.Value;
    }
}

using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Domain;

namespace CueRoster.Application.Auditing;

/// <summary>
/// Marks a change to the setup: event details, halls, zones, teams, entries
/// and music. These are refused while the setup is locked for the show; the
/// program and favorites are not setup and stay open to volunteers.
/// </summary>
#pragma warning disable CA1040 // Marker interface on purpose: being setup is a property of the command type.
public interface ISetupChange : IEventChange;
#pragma warning restore CA1040

/// <summary>Locks the setup for the show. Logged.</summary>
public sealed record LockSetup : ICommand<Unit>, IEventChange;

/// <summary>Unlocks the setup. Logged, so it is clear afterwards who opened it.</summary>
public sealed record UnlockSetup : ICommand<Unit>, IEventChange;

/// <summary>Handles <see cref="LockSetup"/>.</summary>
/// <param name="session">The open event.</param>
public sealed class LockSetupHandler(IEventSession session) : EventCommandHandler<LockSetup, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, LockSetup command)
    {
        evt.LockSetup();
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="UnlockSetup"/>.</summary>
/// <param name="session">The open event.</param>
public sealed class UnlockSetupHandler(IEventSession session) : EventCommandHandler<UnlockSetup, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, UnlockSetup command)
    {
        evt.UnlockSetup();
        return Unit.Value;
    }
}

/// <summary>
/// Refuses <see cref="ISetupChange"/> commands while the setup is locked,
/// before the handler runs, so nothing is changed or logged.
/// </summary>
/// <typeparam name="TCommand">The command type.</typeparam>
/// <typeparam name="TResult">The command's result type.</typeparam>
/// <param name="session">The open event.</param>
public sealed class SetupLockBehavior<TCommand, TResult>(IEventSession session) : ICommandBehavior<TCommand, TResult>
    where TCommand : ICommand<TResult>
{
    /// <inheritdoc />
    public Task<TResult> HandleAsync(TCommand command, Func<Task<TResult>> continuation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(continuation);
        if (command is ISetupChange && session.Current is { IsSetupLocked: true })
        {
            throw new DomainException(DomainErrorCode.SetupLocked, "The setup is locked for the show.");
        }

        return continuation();
    }
}

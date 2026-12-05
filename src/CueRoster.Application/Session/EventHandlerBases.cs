using CueRoster.Application.Messaging;
using CueRoster.Domain;

namespace CueRoster.Application.Session;

/// <summary>
/// Base for command handlers that change the open event. Derived handlers only
/// describe the change; fetching the event and wrapping the result in a task
/// happen here.
/// </summary>
/// <remarks>
/// Domain operations are synchronous and in memory, so handlers stay simple.
/// Logging and saving are handled elsewhere (pipeline and infrastructure).
/// </remarks>
/// <typeparam name="TCommand">The command type.</typeparam>
/// <typeparam name="TResult">The result type of the command.</typeparam>
/// <param name="session">The session holding the open event.</param>
public abstract class EventCommandHandler<TCommand, TResult>(IEventSession session)
    : ICommandHandler<TCommand, TResult>
    where TCommand : ICommand<TResult>
{
    /// <summary>Gets the session, for handlers that also change session state.</summary>
    protected IEventSession Session { get; } = session;

    /// <inheritdoc />
    public Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return Task.FromResult(Execute(Session.RequireCurrent(), command));
    }

    /// <summary>Applies the command to the open event.</summary>
    /// <param name="evt">The open event.</param>
    /// <param name="command">The command.</param>
    /// <returns>The result of the command.</returns>
    protected abstract TResult Execute(CompetitionEvent evt, TCommand command);
}

/// <summary>Base for query handlers that read the open event.</summary>
/// <typeparam name="TQuery">The query type.</typeparam>
/// <typeparam name="TResult">The result type of the query.</typeparam>
/// <param name="session">The session holding the open event.</param>
public abstract class EventQueryHandler<TQuery, TResult>(IEventSession session)
    : IQueryHandler<TQuery, TResult>
    where TQuery : IQuery<TResult>
{
    /// <inheritdoc />
    public Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return Task.FromResult(Read(session.RequireCurrent(), query));
    }

    /// <summary>Reads from the open event.</summary>
    /// <param name="evt">The open event.</param>
    /// <param name="query">The query.</param>
    /// <returns>The result of the query.</returns>
    protected abstract TResult Read(CompetitionEvent evt, TQuery query);
}

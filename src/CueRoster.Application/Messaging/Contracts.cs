namespace CueRoster.Application.Messaging;

// CQRS contracts.
//
// A command changes state (create an event, move an entry, start a track) and
// returns a result. A query only reads state and never changes anything.
// Keeping the two apart makes every change explicit: all changes flow through
// command handlers, which is where the change log, undo and redo hook in.

/// <summary>
/// A request that changes application state and produces a result of type
/// <typeparamref name="TResult"/>.
/// </summary>
/// <typeparam name="TResult">
/// The result type. Use <see cref="Unit"/> when the command returns nothing.
/// </typeparam>
/// <remarks>This is a marker interface; it carries no members.</remarks>
#pragma warning disable CA1040 // Marker interfaces are intentional: they tie a request to its result type.
public interface ICommand<TResult>;

/// <summary>
/// A request that reads application state without changing it and produces a
/// result of type <typeparamref name="TResult"/>.
/// </summary>
/// <typeparam name="TResult">The result type.</typeparam>
/// <remarks>This is a marker interface; it carries no members.</remarks>
public interface IQuery<TResult>;
#pragma warning restore CA1040

/// <summary>Handles one command type. Exactly one handler exists per command.</summary>
/// <typeparam name="TCommand">The command type handled.</typeparam>
/// <typeparam name="TResult">The result type of the command.</typeparam>
public interface ICommandHandler<in TCommand, TResult>
    where TCommand : ICommand<TResult>
{
    /// <summary>Executes the command.</summary>
    /// <param name="command">The command to execute.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The result of the command.</returns>
    Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken);
}

/// <summary>Handles one query type. Exactly one handler exists per query.</summary>
/// <typeparam name="TQuery">The query type handled.</typeparam>
/// <typeparam name="TResult">The result type of the query.</typeparam>
public interface IQueryHandler<in TQuery, TResult>
    where TQuery : IQuery<TResult>
{
    /// <summary>Runs the query.</summary>
    /// <param name="query">The query to run.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The result of the query.</returns>
    Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken);
}

/// <summary>
/// The single entry point the UI uses to talk to the application layer.
/// It finds the handler for a command or query and runs it.
/// </summary>
public interface IDispatcher
{
    /// <summary>Sends a command to its handler.</summary>
    /// <typeparam name="TResult">The result type of the command.</typeparam>
    /// <param name="command">The command to send.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The result produced by the handler.</returns>
    /// <exception cref="InvalidOperationException">No handler is registered for the command.</exception>
    Task<TResult> SendAsync<TResult>(ICommand<TResult> command, CancellationToken cancellationToken = default);

    /// <summary>Sends a query to its handler.</summary>
    /// <typeparam name="TResult">The result type of the query.</typeparam>
    /// <param name="query">The query to send.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The result produced by the handler.</returns>
    /// <exception cref="InvalidOperationException">No handler is registered for the query.</exception>
    Task<TResult> QueryAsync<TResult>(IQuery<TResult> query, CancellationToken cancellationToken = default);
}

/// <summary>
/// The result of a command that has nothing to return, like <c>void</c> for
/// generics. All values are equal.
/// </summary>
public readonly record struct Unit
{
    /// <summary>Gets the only value of <see cref="Unit"/>.</summary>
    public static Unit Value => default;
}

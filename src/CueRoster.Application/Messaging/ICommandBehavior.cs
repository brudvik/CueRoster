namespace CueRoster.Application.Messaging;

/// <summary>
/// A step that wraps every command handler, for concerns that apply to all
/// commands: change logging now, undo/redo and live-lock later.
/// </summary>
/// <remarks>
/// Behaviors run in registration order around the handler: the first
/// registered is the outermost. A behavior calls <c>continuation</c> to go on;
/// not calling it stops the command.
/// </remarks>
/// <typeparam name="TCommand">The command type.</typeparam>
/// <typeparam name="TResult">The result type of the command.</typeparam>
public interface ICommandBehavior<in TCommand, TResult>
    where TCommand : ICommand<TResult>
{
    /// <summary>Runs this step.</summary>
    /// <param name="command">The command being executed.</param>
    /// <param name="continuation">Runs the rest of the pipeline and the handler.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The result of the command.</returns>
    Task<TResult> HandleAsync(TCommand command, Func<Task<TResult>> continuation, CancellationToken cancellationToken);
}

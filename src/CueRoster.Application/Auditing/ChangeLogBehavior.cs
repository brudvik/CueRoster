using System.Text.Json;
using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Domain.Auditing;

namespace CueRoster.Application.Auditing;

/// <summary>
/// Marks a command as a change to the event. Every such command is written to
/// the event's change log when it succeeds.
/// </summary>
#pragma warning disable CA1040 // Marker interface on purpose: being logged is a property of the command type.
public interface IEventChange;
#pragma warning restore CA1040

/// <summary>
/// Writes every successful <see cref="IEventChange"/> command to the change log
/// of the open event, with time, operator, machine and zone, and marks the
/// event as having unsaved changes.
/// </summary>
/// <remarks>
/// Doing this in one pipeline step, instead of in each handler, means a new
/// command cannot forget to log itself. A command that fails (for example by
/// breaking a domain rule) changes nothing and is not logged.
/// </remarks>
/// <typeparam name="TCommand">The command type.</typeparam>
/// <typeparam name="TResult">The result type of the command.</typeparam>
/// <param name="session">The session holding the open event and operator.</param>
/// <param name="time">The clock; replaced by a fixed clock in tests.</param>
public sealed class ChangeLogBehavior<TCommand, TResult>(IEventSession session, TimeProvider time)
    : ICommandBehavior<TCommand, TResult>
    where TCommand : ICommand<TResult>
{
    // Commands are logged as compact JSON. Enum values are written as text so
    // the log stays readable without the source code at hand.
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() },
    };

    /// <inheritdoc />
    public async Task<TResult> HandleAsync(
        TCommand command, Func<Task<TResult>> continuation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(continuation);

        var result = await continuation().ConfigureAwait(false);

        // The event is read after the handler ran, so a command that creates or
        // opens an event is logged in that event.
        if (command is IEventChange && session.Current is { } evt)
        {
            var who = session.CurrentOperator;
            evt.ChangeLog.Append(new ChangeLogEntry(
                Timestamp: time.GetLocalNow(),
                Operator: who.Name,
                Machine: who.Machine,
                Zone: who.Zone,
                Action: typeof(TCommand).Name,
                Details: JsonSerializer.Serialize(command, JsonOptions)));
            session.MarkChanged();
        }

        return result;
    }
}

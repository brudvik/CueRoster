using CueRoster.Application.Events;
using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Domain;
using CueRoster.Domain.Snapshots;

namespace CueRoster.Application.Auditing;

/// <summary>One step that can be undone or redone.</summary>
/// <param name="Action">The command's name, such as "RemoveTeam".</param>
/// <param name="State">The event's content to put back.</param>
/// <param name="IsSetup">Whether the step changed the setup (refused while locked).</param>
public sealed record UndoStep(string Action, EventSnapshot State, bool IsSetup);

/// <summary>
/// The undo and redo stacks of the open event. Each logged change stores the
/// event's content as it was before; undo puts it back.
/// </summary>
/// <remarks>
/// Whole snapshots rather than inverse commands: every command is undoable
/// without writing an inverse for each, and a snapshot cannot drift out of
/// step with the domain rules. Events are small (hundreds of entries), so
/// keeping <see cref="Depth"/> snapshots is cheap. The history belongs to one
/// event object and is dropped when another event is opened.
/// </remarks>
public sealed class UndoHistory
{
    /// <summary>The number of steps kept.</summary>
    public const int Depth = 100;

    private readonly List<UndoStep> _undo = [];
    private readonly List<UndoStep> _redo = [];
    private readonly object _gate = new();
    private CompetitionEvent? _owner;

    /// <summary>Gets the step undo would revert, if any.</summary>
    /// <param name="evt">The open event.</param>
    /// <returns>The step, or <see langword="null"/>.</returns>
    public UndoStep? PeekUndo(CompetitionEvent? evt) => Peek(evt, _undo);

    /// <summary>Gets the step redo would apply again, if any.</summary>
    /// <param name="evt">The open event.</param>
    /// <returns>The step, or <see langword="null"/>.</returns>
    public UndoStep? PeekRedo(CompetitionEvent? evt) => Peek(evt, _redo);

    /// <summary>Records a change that just succeeded; clears the redo stack.</summary>
    /// <param name="evt">The open event.</param>
    /// <param name="step">The step, with the state from before the change.</param>
    public void Record(CompetitionEvent evt, UndoStep step)
    {
        lock (_gate)
        {
            Follow(evt);
            _undo.Add(step);
            if (_undo.Count > Depth)
            {
                _undo.RemoveAt(0);
            }

            _redo.Clear();
        }
    }

    /// <summary>Takes the last step from one stack and puts its counterpart on the other.</summary>
    /// <param name="evt">The open event.</param>
    /// <param name="redo">Whether to redo rather than undo.</param>
    /// <returns>The step taken; its state is what to restore.</returns>
    /// <exception cref="DomainException">There is nothing to undo or redo, or the setup is locked.</exception>
    public UndoStep Take(CompetitionEvent evt, bool redo)
    {
        ArgumentNullException.ThrowIfNull(evt);
        lock (_gate)
        {
            Follow(evt);
            var from = redo ? _redo : _undo;
            var to = redo ? _undo : _redo;
            if (from.Count == 0)
            {
                throw new DomainException(DomainErrorCode.NothingToUndo, "There is nothing to undo.");
            }

            var step = from[^1];
            if (step.IsSetup && evt.IsSetupLocked)
            {
                throw new DomainException(DomainErrorCode.SetupLocked, "The setup is locked for the show.");
            }

            from.RemoveAt(from.Count - 1);
            to.Add(step with { State = evt.ToSnapshot() });
            return step;
        }
    }

    private UndoStep? Peek(CompetitionEvent? evt, List<UndoStep> stack)
    {
        lock (_gate)
        {
            return evt is not null && ReferenceEquals(evt, _owner) && stack.Count > 0 ? stack[^1] : null;
        }
    }

    // A different event object means another event was opened or created.
    private void Follow(CompetitionEvent evt)
    {
        if (!ReferenceEquals(evt, _owner))
        {
            _owner = evt;
            _undo.Clear();
            _redo.Clear();
        }
    }
}

/// <summary>
/// Records every logged change in the <see cref="UndoHistory"/>, with the
/// event's content from before it ran.
/// </summary>
/// <typeparam name="TCommand">The command type.</typeparam>
/// <typeparam name="TResult">The command's result type.</typeparam>
/// <param name="session">The open event.</param>
/// <param name="history">The undo history.</param>
public sealed class UndoBehavior<TCommand, TResult>(IEventSession session, UndoHistory history)
    : ICommandBehavior<TCommand, TResult>
    where TCommand : ICommand<TResult>
{
    /// <inheritdoc />
    public async Task<TResult> HandleAsync(
        TCommand command, Func<Task<TResult>> continuation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(continuation);

        // Not undoable: creating an event starts a new history; the operator
        // and the lock are about who may do what, not the event's content.
        // Bringing back a zone package's log only adds to the log, which undo never touches.
        var undoable = command is IEventChange
            and not (CreateEvent or SetOperator or LockSetup or UnlockSetup or Persistence.MergeZonePackage);
        var evt = session.Current;
        var before = undoable ? evt?.ToSnapshot() : null;

        var result = await continuation().ConfigureAwait(true); // back on the UI thread, like the event

        if (before is not null && evt is not null && ReferenceEquals(evt, session.Current))
        {
            history.Record(evt, new UndoStep(typeof(TCommand).Name, before, command is ISetupChange));
        }

        return result;
    }
}

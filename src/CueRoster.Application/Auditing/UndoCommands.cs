using System.Text.Json;
using CueRoster.Application.Messaging;
using CueRoster.Application.Session;

namespace CueRoster.Application.Auditing;

/// <summary>Undoes the last change. Returns the undone command's name.</summary>
public sealed record Undo : ICommand<string>;

/// <summary>Redoes the last undone change. Returns the redone command's name.</summary>
public sealed record Redo : ICommand<string>;

/// <summary>What undo and redo would do now, for the ribbon.</summary>
/// <param name="UndoAction">The command undo would revert, or <see langword="null"/>.</param>
/// <param name="RedoAction">The command redo would apply again, or <see langword="null"/>.</param>
public sealed record UndoState(string? UndoAction, string? RedoAction);

/// <summary>Reads the <see cref="UndoState"/>.</summary>
public sealed record GetUndoState : IQuery<UndoState>;

/// <summary>
/// Handles <see cref="Undo"/>, <see cref="Redo"/> and <see cref="GetUndoState"/>.
/// Undo and redo are themselves written to the change log (the log is never
/// rewritten), naming the command they reverted or applied.
/// </summary>
/// <param name="session">The open event.</param>
/// <param name="history">The undo history.</param>
/// <param name="time">The clock for the log.</param>
public sealed class UndoHandler(IEventSession session, UndoHistory history, TimeProvider time) :
    ICommandHandler<Undo, string>,
    ICommandHandler<Redo, string>,
    IQueryHandler<GetUndoState, UndoState>
{
    /// <inheritdoc />
    public Task<string> HandleAsync(Undo command, CancellationToken cancellationToken) =>
        Task.FromResult(Apply(redo: false));

    /// <inheritdoc />
    public Task<string> HandleAsync(Redo command, CancellationToken cancellationToken) =>
        Task.FromResult(Apply(redo: true));

    /// <inheritdoc />
    public Task<UndoState> HandleAsync(GetUndoState query, CancellationToken cancellationToken) =>
        Task.FromResult(new UndoState(
            Available(history.PeekUndo(session.Current)), Available(history.PeekRedo(session.Current))));

    // A setup step cannot be undone while the setup is locked, so it is not offered.
    private string? Available(UndoStep? step) =>
        step is null || (step.IsSetup && session.Current?.IsSetupLocked == true) ? null : step.Action;

    private string Apply(bool redo)
    {
        var evt = session.RequireCurrent();
        var step = history.Take(evt, redo);
        evt.RestoreState(step.State);
        var name = redo ? nameof(Redo) : nameof(Undo);
        ChangeLogWriter.Append(session, time, name, JsonSerializer.Serialize(new { Action = step.Action }));
        return step.Action;
    }
}

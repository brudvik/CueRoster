using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Domain;

namespace CueRoster.Application.Queries;

/// <summary>
/// Reads the state of the open document for the window title, status bar and
/// File page. Works without an open event (then <see cref="DocumentState.IsOpen"/> is false).
/// </summary>
public sealed record GetDocumentState : IQuery<DocumentState>;

/// <summary>The open document, as the shell shows it.</summary>
/// <param name="IsOpen">Whether an event is open.</param>
/// <param name="Event">The event's identity, or <see langword="null"/>.</param>
/// <param name="Name">The event's name, or <see langword="null"/>.</param>
/// <param name="Date">The event's date, if set.</param>
/// <param name="FilePath">Where it is saved, or <see langword="null"/> when never saved.</param>
/// <param name="HasUnsavedChanges">Whether there are changes since the last save.</param>
/// <param name="OperatorName">Who is at the controls.</param>
/// <param name="OperatorZone">The zone this computer runs, if chosen.</param>
/// <param name="IsSetupLocked">Whether the setup is locked for the show.</param>
public sealed record DocumentState(
    bool IsOpen,
    EventId? Event,
    string? Name,
    DateOnly? Date,
    string? FilePath,
    bool HasUnsavedChanges,
    string OperatorName,
    ZoneId? OperatorZone,
    bool IsSetupLocked = false);

/// <summary>Handles <see cref="GetDocumentState"/>.</summary>
/// <param name="session">The session.</param>
public sealed class GetDocumentStateHandler(IEventSession session) : IQueryHandler<GetDocumentState, DocumentState>
{
    /// <inheritdoc />
    public Task<DocumentState> HandleAsync(GetDocumentState query, CancellationToken cancellationToken)
    {
        var evt = session.Current;
        var who = session.CurrentOperator;
        return Task.FromResult(new DocumentState(
            evt is not null, evt?.Id, evt?.Name, evt?.Date, session.FilePath, session.HasUnsavedChanges, who.Name, who.Zone,
            evt?.IsSetupLocked ?? false));
    }
}

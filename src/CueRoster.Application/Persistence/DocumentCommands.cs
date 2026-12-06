using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Domain;
using CueRoster.Domain.Snapshots;

namespace CueRoster.Application.Persistence;

// Opening and saving are not changes to the event, so they are not
// IEventChange and do not appear in the change log.

/// <summary>Opens a <c>.cueroster</c> document, replacing any open event.</summary>
/// <param name="Path">The document path.</param>
public sealed record OpenEvent(string Path) : ICommand<EventId>;

/// <summary>Saves the open event.</summary>
/// <param name="Path">
/// Where to save ("Save as"), or <see langword="null"/> to save to the file it
/// was opened from or last saved to.
/// </param>
public sealed record SaveEvent(string? Path) : ICommand<SaveResult>;

/// <summary>Handles <see cref="OpenEvent"/>.</summary>
/// <param name="session">The session the event is opened in.</param>
/// <param name="documents">Reads the document.</param>
/// <param name="recovery">The replaced event's recovery point is removed: the user saved or discarded it.</param>
public sealed class OpenEventCommandHandler(IEventSession session, IEventDocumentStore documents, IRecoveryStore recovery)
    : ICommandHandler<OpenEvent, EventId>
{
    /// <inheritdoc />
    public async Task<EventId> HandleAsync(OpenEvent command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        // ConfigureAwait(true): the event and the session are only touched on
        // the caller's (UI) thread, so come back to it after the await.
        var evt = await documents.OpenAsync(command.Path, cancellationToken).ConfigureAwait(true);
        var replaced = session.Current;
        session.Open(evt, command.Path);
        if (replaced is not null && replaced.Id != evt.Id)
        {
            recovery.Delete(replaced.Id);
        }

        return evt.Id;
    }
}

/// <summary>Handles <see cref="SaveEvent"/>.</summary>
/// <param name="session">The session holding the open event.</param>
/// <param name="documents">Writes the document.</param>
/// <param name="recovery">Its recovery point is removed once the event is safely saved.</param>
public sealed class SaveEventCommandHandler(IEventSession session, IEventDocumentStore documents, IRecoveryStore recovery)
    : ICommandHandler<SaveEvent, SaveResult>
{
    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">No path is given and the event has never been saved.</exception>
    public async Task<SaveResult> HandleAsync(SaveEvent command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var evt = session.RequireCurrent();
        var path = command.Path ?? session.FilePath
            ?? throw new InvalidOperationException("The event has not been saved before; a path is required.");

        // The store takes its snapshot before its first await; edits made while
        // the music is copied are not in the file, so they must stay unsaved.
        var revision = session.Revision;
        var result = await documents.SaveAsync(evt, path, cancellationToken).ConfigureAwait(true);
        session.MarkSaved(path);
        if (session.Revision != revision + 1 || !ReferenceEquals(session.Current, evt))
        {
            session.MarkChanged();
        }
        else
        {
            recovery.Delete(evt.Id);
        }

        return result;
    }
}

/// <summary>
/// Saves a zone package: the open event cut down to one zone, with only the
/// music that zone needs. The open event and its file are not changed.
/// </summary>
/// <param name="Zone">The zone.</param>
/// <param name="Path">Where to save the package.</param>
public sealed record SaveZonePackage(ZoneId Zone, string Path) : ICommand<SaveResult>;

/// <summary>Handles <see cref="SaveZonePackage"/>.</summary>
/// <param name="session">The open event.</param>
/// <param name="documents">Writes the package.</param>
public sealed class SaveZonePackageCommandHandler(IEventSession session, IEventDocumentStore documents)
    : ICommandHandler<SaveZonePackage, SaveResult>
{
    /// <inheritdoc />
    public Task<SaveResult> HandleAsync(SaveZonePackage command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var snapshot = ZonePackage.Create(session.RequireCurrent().ToSnapshot(), command.Zone.Value);
        return documents.SaveAsync(CompetitionEvent.FromSnapshot(snapshot), command.Path, cancellationToken);
    }
}

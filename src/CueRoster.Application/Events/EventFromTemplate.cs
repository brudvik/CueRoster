using System.Text.Json.Serialization;
using CueRoster.Application.Auditing;
using CueRoster.Application.Messaging;
using CueRoster.Application.Persistence;
using CueRoster.Application.Session;
using CueRoster.Domain;
using CueRoster.Domain.Snapshots;

namespace CueRoster.Application.Events;

/// <summary>
/// Starts a new event from an earlier one, such as last year's championship:
/// the halls, floors, favorites, logo and colour come along, and the teams
/// with their entries and music when <paramref name="KeepTeams"/> is set. The
/// change log, the setup lock and the plan's lines start empty, so nothing
/// from the earlier day is mistaken for this one. The new event is unsaved.
/// </summary>
/// <param name="Path">The earlier event's document. Not logged: a path can show the user's name.</param>
/// <param name="Name">The new event's name.</param>
/// <param name="Date">The new event's day, if known.</param>
/// <param name="KeepTeams">Whether the teams, entries, music and run orders come along.</param>
public sealed record CreateEventFrom([property: JsonIgnore] string Path, string Name, DateOnly? Date, bool KeepTeams)
    : ICommand<EventId>, IEventChange
{
    /// <summary>Gets the earlier event's file name, which the change log shows instead of the path.</summary>
    public string Template => System.IO.Path.GetFileName(Path);
}

/// <summary>Handles <see cref="CreateEventFrom"/>.</summary>
/// <param name="session">The session the new event is opened in.</param>
/// <param name="documents">Reads the earlier event, and puts its music in this computer's store.</param>
/// <param name="recovery">The replaced event's recovery point is removed: the user saved or discarded it.</param>
public sealed class CreateEventFromCommandHandler(IEventSession session, IEventDocumentStore documents, IRecoveryStore recovery)
    : ICommandHandler<CreateEventFrom, EventId>
{
    /// <inheritdoc />
    public async Task<EventId> HandleAsync(CreateEventFrom command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        ArgumentException.ThrowIfNullOrWhiteSpace(command.Name);

        // ConfigureAwait(true): the session is only touched on the caller's (UI) thread.
        var earlier = await documents.OpenAsync(command.Path, cancellationToken).ConfigureAwait(true);
        var evt = CompetitionEvent.FromSnapshot(Template(earlier.ToSnapshot(), command));

        var replaced = session.Current;
        session.Open(evt, filePath: null);
        if (replaced is not null)
        {
            recovery.Delete(replaced.Id);
        }

        return evt.Id;
    }

    /// <summary>The earlier event's snapshot made into a new event's.</summary>
    /// <param name="earlier">The earlier event.</param>
    /// <param name="command">The new name, day and what to keep.</param>
    /// <returns>The new event's snapshot.</returns>
    internal static EventSnapshot Template(EventSnapshot earlier, CreateEventFrom command) => earlier with
    {
        // A new identity: this computer's floor choice and recovery point belong to the earlier event.
        Id = Guid.NewGuid(),
        Name = command.Name.Trim(),
        Date = command.Date,
        ChangeLog = [],
        SetupLocked = false,
        Teams = command.KeepTeams ? earlier.Teams : [],

        // Without teams the lines have nothing to point at; the start time and changeover are still a good guess.
        RunOrders = command.KeepTeams ? earlier.RunOrders : [.. earlier.RunOrders.Select(r => r with { Items = [] })],
    };
}

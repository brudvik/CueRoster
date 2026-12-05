using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Domain;
using CueRoster.Domain.Auditing;

namespace CueRoster.Application.Queries;

/// <summary>Gets the change log of the open event, oldest first.</summary>
/// <param name="Zone">Only changes made while running this zone, or <see langword="null"/> for all.</param>
public sealed record GetChangeLog(ZoneId? Zone) : IQuery<IReadOnlyList<ChangeLogEntry>>;

/// <summary>Handles <see cref="GetChangeLog"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class GetChangeLogHandler(IEventSession session)
    : EventQueryHandler<GetChangeLog, IReadOnlyList<ChangeLogEntry>>(session)
{
    /// <inheritdoc />
    protected override IReadOnlyList<ChangeLogEntry> Read(CompetitionEvent evt, GetChangeLog query) =>
        query.Zone is { } zone
            ? evt.ChangeLog.Entries.Where(entry => entry.Zone == zone).ToList()
            : evt.ChangeLog.Entries.ToList();
}

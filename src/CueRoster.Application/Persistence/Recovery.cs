using CueRoster.Application.Messaging;
using CueRoster.Application.Playback;
using CueRoster.Application.Session;
using CueRoster.Domain;
using CueRoster.Domain.Snapshots;

namespace CueRoster.Application.Persistence;

/// <summary>
/// A copy of an event with unsaved changes, kept on this computer in case
/// CueRoster or the computer stops unexpectedly in the middle of a show.
/// </summary>
/// <param name="Event">The event as it was.</param>
/// <param name="FilePath">Where the event was saved before, or <see langword="null"/> when never saved.</param>
/// <param name="SavedAt">When the copy was made.</param>
/// <param name="Zone">The zone this computer was playing.</param>
/// <param name="ProgramItem">The program line the player stood on, to pick up from there.</param>
public sealed record RecoveryPoint(
    EventSnapshot Event, string? FilePath, DateTimeOffset SavedAt, ZoneId? Zone, ProgramItemId? ProgramItem);

/// <summary>Keeps recovery points. Only the event is stored: its music is already in the media store.</summary>
public interface IRecoveryStore
{
    /// <summary>Writes or replaces the recovery point of its event.</summary>
    /// <param name="point">The recovery point.</param>
    void Save(RecoveryPoint point);

    /// <summary>Reads every recovery point left behind; damaged ones are skipped.</summary>
    /// <returns>The points, newest first.</returns>
    IReadOnlyList<RecoveryPoint> LoadAll();

    /// <summary>Removes the recovery point of an event, if there is one.</summary>
    /// <param name="evt">The event.</param>
    void Delete(EventId evt);
}

/// <summary>
/// Saves a recovery point if the open event has unsaved changes. The desktop
/// sends it on a timer; the snapshot is taken on the caller's thread, where
/// changes happen, so it is never half-done.
/// </summary>
public sealed record SaveRecoveryPoint : ICommand<bool>;

/// <summary>Lists recovery points left by a previous run, newest first.</summary>
public sealed record GetRecoveryPoints : IQuery<IReadOnlyList<RecoveryPoint>>;

/// <summary>
/// Opens an event from its recovery point: as unsaved, with its old file
/// path, and with the player standing on the line it was on.
/// </summary>
/// <param name="Event">The event to recover.</param>
public sealed record RecoverEvent(EventId Event) : ICommand<EventId>;

/// <summary>Throws away an event's recovery point, such as after a deliberate "don't save".</summary>
/// <param name="Event">The event.</param>
public sealed record DiscardRecovery(EventId Event) : ICommand<Unit>;

/// <summary>Handles the recovery commands and query.</summary>
/// <param name="session">The open event.</param>
/// <param name="store">Where recovery points are kept.</param>
/// <param name="player">Tells, and later restores, where the show was.</param>
/// <param name="time">The clock.</param>
public sealed class RecoveryHandler(IEventSession session, IRecoveryStore store, ShowPlayer player, TimeProvider time) :
    ICommandHandler<SaveRecoveryPoint, bool>,
    IQueryHandler<GetRecoveryPoints, IReadOnlyList<RecoveryPoint>>,
    ICommandHandler<RecoverEvent, EventId>,
    ICommandHandler<DiscardRecovery, Unit>
{
    /// <inheritdoc />
    public Task<bool> HandleAsync(SaveRecoveryPoint command, CancellationToken cancellationToken)
    {
        if (session.Current is not { } evt || !session.HasUnsavedChanges)
        {
            return Task.FromResult(false);
        }

        var status = player.GetStatus();
        var item = status.Source == PlaybackSource.Program ? status.CurrentItem : null;
        store.Save(new RecoveryPoint(evt.ToSnapshot(), session.FilePath, time.GetLocalNow(), status.Zone, item ?? status.NextItem));
        return Task.FromResult(true);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<RecoveryPoint>> HandleAsync(GetRecoveryPoints query, CancellationToken cancellationToken) =>
        Task.FromResult(store.LoadAll());

    /// <inheritdoc />
    public Task<EventId> HandleAsync(RecoverEvent command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var point = store.LoadAll().FirstOrDefault(p => p.Event.Id == command.Event.Value)
            ?? throw new DomainException(DomainErrorCode.NotFound, $"No recovery point for event {command.Event}.");

        var evt = CompetitionEvent.FromSnapshot(point.Event);
        session.Open(evt, point.FilePath);
        session.MarkChanged();   // what was recovered is not saved in the event's own file yet

        if (point.Zone is { } zone && evt.Zones.Any(z => z.Id == zone))
        {
            player.SelectZone(zone);
            if (point.ProgramItem is { } item && evt.GetRunOrder(zone).Items.Any(i => i.Id == item))
            {
                player.CueItem(item);
            }
        }

        return Task.FromResult(evt.Id);
    }

    /// <inheritdoc />
    public Task<Unit> HandleAsync(DiscardRecovery command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        store.Delete(command.Event);
        return Task.FromResult(Unit.Value);
    }
}

using CueRoster.Application.Messaging;
using CueRoster.Application.Session;

namespace CueRoster.Application.Persistence;

/// <summary>
/// Closes the open event without saving. The UI asks about unsaved changes
/// first; this command does not. Playback stops, because the player follows
/// the session. Closing is deliberate, so the event's recovery point goes too.
/// </summary>
public sealed record CloseEvent : ICommand<Unit>;

/// <summary>Handles <see cref="CloseEvent"/>.</summary>
/// <param name="session">The session to close.</param>
/// <param name="recovery">Where the event's recovery point is removed.</param>
public sealed class CloseEventCommandHandler(IEventSession session, IRecoveryStore recovery) : ICommandHandler<CloseEvent, Unit>
{
    /// <inheritdoc />
    public Task<Unit> HandleAsync(CloseEvent command, CancellationToken cancellationToken)
    {
        if (session.Current is { } evt)
        {
            recovery.Delete(evt.Id);
        }

        session.Close();
        return Task.FromResult(Unit.Value);
    }
}

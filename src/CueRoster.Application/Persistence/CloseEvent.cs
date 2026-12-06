using CueRoster.Application.Messaging;
using CueRoster.Application.Session;

namespace CueRoster.Application.Persistence;

/// <summary>
/// Closes the open event without saving. The UI asks about unsaved changes
/// first; this command does not. Playback stops, because the player follows
/// the session.
/// </summary>
public sealed record CloseEvent : ICommand<Unit>;

/// <summary>Handles <see cref="CloseEvent"/>.</summary>
/// <param name="session">The session to close.</param>
public sealed class CloseEventCommandHandler(IEventSession session) : ICommandHandler<CloseEvent, Unit>
{
    /// <inheritdoc />
    public Task<Unit> HandleAsync(CloseEvent command, CancellationToken cancellationToken)
    {
        session.Close();
        return Task.FromResult(Unit.Value);
    }
}

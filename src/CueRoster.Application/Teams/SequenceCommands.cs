using CueRoster.Application.Auditing;
using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Domain;
using CueRoster.Domain.Teams;

namespace CueRoster.Application.Teams;

/// <summary>
/// Sets how an entry's tracks run on their own after GO, or (with
/// <see langword="null"/>) makes each track need its own GO again. Part of the
/// setup: refused while the setup is locked.
/// </summary>
/// <param name="Entry">The entry.</param>
/// <param name="Sequence">The waits, transitions, fade and cue points, or <see langword="null"/>.</param>
public sealed record SetSequence(EntryId Entry, EntrySequence? Sequence) : ICommand<Unit>, ISetupChange;

/// <summary>Handles <see cref="SetSequence"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class SetSequenceHandler(IEventSession session) : EventCommandHandler<SetSequence, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, SetSequence command)
    {
        evt.SetSequence(command.Entry, command.Sequence);
        return Unit.Value;
    }
}

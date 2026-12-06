using CueRoster.Application.Auditing;
using CueRoster.Application.Messaging;
using CueRoster.Application.Playback;
using CueRoster.Application.Session;
using CueRoster.Domain;

namespace CueRoster.Application.Scheduling;

/// <summary>Schedules an entry in a zone's run order (program).</summary>
/// <param name="Zone">The zone.</param>
/// <param name="Entry">The entry; it must not already be scheduled anywhere.</param>
/// <param name="Index">Where to insert it, or <see langword="null"/> to add it last.</param>
public sealed record ScheduleEntry(ZoneId Zone, EntryId Entry, int? Index) : ICommand<ProgramItemId>, IEventChange;

/// <summary>Adds a break (pause, prize-giving) to a zone's run order.</summary>
/// <param name="Zone">The zone.</param>
/// <param name="Label">The text shown for the break.</param>
/// <param name="Index">Where to insert it, or <see langword="null"/> to add it last.</param>
public sealed record AddBreak(ZoneId Zone, string Label, int? Index) : ICommand<ProgramItemId>, IEventChange;

/// <summary>Changes the text of a break.</summary>
/// <param name="Zone">The zone.</param>
/// <param name="Item">The break line.</param>
/// <param name="Label">The new text.</param>
public sealed record RenameBreak(ZoneId Zone, ProgramItemId Item, string Label) : ICommand<Unit>, IEventChange;

/// <summary>Moves a line in a zone's run order. Volunteers may do this on the day; it is logged.</summary>
/// <param name="Zone">The zone.</param>
/// <param name="Item">The line to move.</param>
/// <param name="NewIndex">The position after the move.</param>
public sealed record MoveProgramItem(ZoneId Zone, ProgramItemId Item, int NewIndex) : ICommand<Unit>, IEventChange;

/// <summary>Removes a line from a zone's run order. A removed entry stays registered.</summary>
/// <param name="Zone">The zone.</param>
/// <param name="Item">The line to remove.</param>
public sealed record RemoveProgramItem(ZoneId Zone, ProgramItemId Item) : ICommand<Unit>, IEventChange;

/// <summary>Handles <see cref="ScheduleEntry"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class ScheduleEntryHandler(IEventSession session)
    : EventCommandHandler<ScheduleEntry, ProgramItemId>(session)
{
    /// <inheritdoc />
    protected override ProgramItemId Execute(CompetitionEvent evt, ScheduleEntry command) =>
        evt.ScheduleEntry(command.Zone, command.Entry, command.Index);
}

/// <summary>Handles <see cref="AddBreak"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class AddBreakHandler(IEventSession session) : EventCommandHandler<AddBreak, ProgramItemId>(session)
{
    /// <inheritdoc />
    protected override ProgramItemId Execute(CompetitionEvent evt, AddBreak command) =>
        evt.AddBreak(command.Zone, command.Label, command.Index);
}

/// <summary>Handles <see cref="RenameBreak"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class RenameBreakHandler(IEventSession session) : EventCommandHandler<RenameBreak, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, RenameBreak command)
    {
        evt.RenameBreak(command.Zone, command.Item, command.Label);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="MoveProgramItem"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class MoveProgramItemHandler(IEventSession session)
    : EventCommandHandler<MoveProgramItem, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, MoveProgramItem command)
    {
        evt.MoveProgramItem(command.Zone, command.Item, command.NewIndex);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="RemoveProgramItem"/>.</summary>
/// <param name="session">The session holding the open event.</param>
/// <param name="player">Tells which line is playing; that line cannot be removed.</param>
public sealed class RemoveProgramItemHandler(IEventSession session, ShowPlayer player)
    : EventCommandHandler<RemoveProgramItem, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, RemoveProgramItem command)
    {
        // Pulling the line that is on the floor out of the program is almost
        // always a slip; stop or move on first.
        var status = player.GetStatus();
        if (status.State != PlaybackState.Idle && status.Source == PlaybackSource.Program
            && status.CurrentItem == command.Item)
        {
            throw new DomainException(DomainErrorCode.ItemIsPlaying, "The program line is playing.");
        }

        evt.RemoveProgramItem(command.Zone, command.Item);
        return Unit.Value;
    }
}

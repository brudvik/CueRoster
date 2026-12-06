using CueRoster.Application.Auditing;
using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Domain;

namespace CueRoster.Application.Scheduling;

// Planning times. Allowed while the setup is locked: a late start or a longer
// lunch is decided on the day. Logged like every other change.

/// <summary>Sets when a zone's program starts and the changeover between entries.</summary>
/// <param name="Zone">The zone.</param>
/// <param name="StartTime">The time of day it starts, or <see langword="null"/> when not planned.</param>
/// <param name="Changeover">The time between two entries.</param>
public sealed record SetSchedule(ZoneId Zone, TimeOnly? StartTime, TimeSpan Changeover) : ICommand<Unit>, IEventChange;

/// <summary>Sets how long a break lasts.</summary>
/// <param name="Zone">The zone.</param>
/// <param name="Item">The break line.</param>
/// <param name="Duration">The length, or <see langword="null"/> when not given.</param>
public sealed record SetBreakDuration(ZoneId Zone, ProgramItemId Item, TimeSpan? Duration) : ICommand<Unit>, IEventChange;

/// <summary>Sets what the speaker says when an entry is announced.</summary>
/// <param name="Entry">The entry.</param>
/// <param name="Text">The text, or <see langword="null"/> for none.</param>
public sealed record SetAnnouncement(EntryId Entry, string? Text) : ICommand<Unit>, IEventChange;

/// <summary>Handles <see cref="SetSchedule"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class SetScheduleHandler(IEventSession session) : EventCommandHandler<SetSchedule, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, SetSchedule command)
    {
        evt.SetSchedule(command.Zone, command.StartTime, command.Changeover);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="SetBreakDuration"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class SetBreakDurationHandler(IEventSession session) : EventCommandHandler<SetBreakDuration, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, SetBreakDuration command)
    {
        evt.SetBreakDuration(command.Zone, command.Item, command.Duration);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="SetAnnouncement"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class SetAnnouncementHandler(IEventSession session) : EventCommandHandler<SetAnnouncement, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, SetAnnouncement command)
    {
        evt.SetAnnouncement(command.Entry, command.Text);
        return Unit.Value;
    }
}

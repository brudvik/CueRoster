using CueRoster.Application.Session;
using CueRoster.Domain.Auditing;

namespace CueRoster.Application.Auditing;

/// <summary>
/// Writes one line in the open event's change log, stamped with the time and
/// who is at the controls, and (usually) marks the event as changed.
/// </summary>
public static class ChangeLogWriter
{
    /// <summary>Appends a log line, if an event is open.</summary>
    /// <param name="session">The open event and its operator.</param>
    /// <param name="time">The clock.</param>
    /// <param name="action">The action's name, such as a command name.</param>
    /// <param name="details">The action's values, as JSON.</param>
    /// <param name="markChanged">Whether the line makes the event unsaved; <see langword="false"/> for a <see cref="IQuietChange"/>.</param>
    public static void Append(IEventSession session, TimeProvider time, string action, string details, bool markChanged = true)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(time);
        if (session.Current is not { } evt)
        {
            return;
        }

        var who = session.CurrentOperator;
        evt.ChangeLog.Append(new ChangeLogEntry(time.GetLocalNow(), who.Name, who.Machine, who.Zone, action, details));
        if (markChanged)
        {
            session.MarkChanged();
        }
    }
}

namespace CueRoster.Domain.Auditing;

/// <summary>
/// One recorded change to the event: who changed what, where and when.
/// </summary>
/// <param name="Timestamp">When the change was made (UTC offset included).</param>
/// <param name="Operator">The name the operator gave when opening the event.</param>
/// <param name="Machine">The computer the change was made on.</param>
/// <param name="Zone">The zone the operator was running, or <see langword="null"/> when setting up.</param>
/// <param name="Action">What was done: the command name, for example <c>MoveProgramItem</c>.</param>
/// <param name="Details">The command's values as JSON, so the change can be shown and explained later.</param>
public sealed record ChangeLogEntry(
    DateTimeOffset Timestamp,
    string Operator,
    string Machine,
    ZoneId? Zone,
    string Action,
    string Details);

/// <summary>
/// The event's change log. Entries can be added and read, never edited or
/// removed, so organisers can rely on it when answering questions or protests
/// after the event.
/// </summary>
/// <remarks>
/// The log travels inside the event document, so a zone package returned by
/// a volunteer brings its changes back to the organiser.
/// </remarks>
public sealed class ChangeLog
{
    private readonly List<ChangeLogEntry> _entries = [];

    /// <summary>Creates an empty log.</summary>
    public ChangeLog() => Entries = _entries.AsReadOnly();

    /// <summary>
    /// Gets all entries, oldest first. This is a read-only wrapper: casting it
    /// back to a list does not allow changes, which keeps the log append-only.
    /// </summary>
    public IReadOnlyList<ChangeLogEntry> Entries { get; }

    /// <summary>Adds an entry at the end of the log.</summary>
    /// <param name="entry">The change to record.</param>
    public void Append(ChangeLogEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);
        _entries.Add(entry);
    }
}

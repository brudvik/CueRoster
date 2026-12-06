using CueRoster.Domain;

namespace CueRoster.Application.Session;

/// <summary>
/// Who is operating, on which computer and for which zone. Recorded with every
/// change in the change log.
/// </summary>
/// <param name="Name">The name the operator gave when opening the event.</param>
/// <param name="Machine">The computer's name.</param>
/// <param name="Zone">The zone being run, or <see langword="null"/> while setting up the event.</param>
public sealed record OperatorContext(string Name, string Machine, ZoneId? Zone)
{
    /// <summary>
    /// Gets the context used before an operator has given a name: the
    /// computer's user account, which is better than nothing in the log.
    /// </summary>
    public static OperatorContext Unknown => new(Environment.UserName, Environment.MachineName, null);
}

/// <summary>
/// Holds the event that is open in this application instance, and who operates it.
/// </summary>
/// <remarks>
/// One event is open at a time, as one document is in a word processor.
/// Command and query handlers read the event from here; persistence (open and
/// save) is added by the infrastructure layer.
/// </remarks>
public interface IEventSession
{
    /// <summary>Raised after the open event, the operator or the unsaved state changes.</summary>
    event EventHandler? Changed;

    /// <summary>Gets the open event, or <see langword="null"/> when none is open.</summary>
    CompetitionEvent? Current { get; }

    /// <summary>Gets who is operating.</summary>
    OperatorContext CurrentOperator { get; }

    /// <summary>Gets whether the open event has changes that are not saved yet.</summary>
    bool HasUnsavedChanges { get; }

    /// <summary>Gets the document the open event was opened from or last saved to; <see langword="null"/> for a new event.</summary>
    string? FilePath { get; }

    /// <summary>Gets the open event.</summary>
    /// <returns>The open event.</returns>
    /// <exception cref="NoEventOpenException">No event is open.</exception>
    CompetitionEvent RequireCurrent();

    /// <summary>Makes <paramref name="evt"/> the open event, replacing any other.</summary>
    /// <param name="evt">The event to open.</param>
    /// <param name="filePath">The document it came from, or <see langword="null"/> for a new, unsaved event.</param>
    void Open(CompetitionEvent evt, string? filePath);

    /// <summary>Closes the open event, if any.</summary>
    void Close();

    /// <summary>Sets who is operating.</summary>
    /// <param name="context">The operator, machine and zone.</param>
    void SetOperator(OperatorContext context);

    /// <summary>Gets a number that grows with every open, change and save, to tell whether anything happened in between.</summary>
    long Revision { get; }

    /// <summary>Records that the open event has changed since it was last saved.</summary>
    void MarkChanged();

    /// <summary>Records that the open event has just been saved.</summary>
    /// <param name="filePath">The document it was saved to.</param>
    void MarkSaved(string filePath);
}

/// <summary>In-memory <see cref="IEventSession"/>; one instance per running application.</summary>
public sealed class EventSession : IEventSession
{
    /// <inheritdoc />
    public event EventHandler? Changed;

    /// <inheritdoc />
    public CompetitionEvent? Current { get; private set; }

    /// <inheritdoc />
    public OperatorContext CurrentOperator { get; private set; } = OperatorContext.Unknown;

    /// <inheritdoc />
    public bool HasUnsavedChanges { get; private set; }

    /// <inheritdoc />
    public long Revision { get; private set; }

    /// <inheritdoc />
    public string? FilePath { get; private set; }

    /// <inheritdoc />
    public CompetitionEvent RequireCurrent() => Current ?? throw new NoEventOpenException();

    /// <inheritdoc />
    public void Open(CompetitionEvent evt, string? filePath)
    {
        ArgumentNullException.ThrowIfNull(evt);
        Current = evt;
        FilePath = filePath;
        HasUnsavedChanges = filePath is null;

        // A zone belongs to one event; keep the operator's name but not a zone
        // the new event may not have.
        CurrentOperator = CurrentOperator with { Zone = null };
        RaiseChanged();
    }

    /// <inheritdoc />
    public void Close()
    {
        Current = null;
        FilePath = null;
        HasUnsavedChanges = false;
        RaiseChanged();
    }

    /// <inheritdoc />
    public void SetOperator(OperatorContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        CurrentOperator = context;
        RaiseChanged();
    }

    /// <inheritdoc />
    public void MarkChanged()
    {
        HasUnsavedChanges = true;
        RaiseChanged();
    }

    /// <inheritdoc />
    public void MarkSaved(string filePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        FilePath = filePath;
        HasUnsavedChanges = false;
        RaiseChanged();
    }

    private void RaiseChanged()
    {
        Revision++;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}

/// <summary>Thrown when a command or query needs an open event and none is open.</summary>
public sealed class NoEventOpenException : InvalidOperationException
{
    /// <summary>Creates the exception with the default message.</summary>
    public NoEventOpenException()
        : base("No event is open.")
    {
    }

    /// <summary>Creates the exception with a custom message.</summary>
    /// <param name="message">The message.</param>
    public NoEventOpenException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a custom message and cause.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public NoEventOpenException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

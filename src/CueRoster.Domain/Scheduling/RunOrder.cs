namespace CueRoster.Domain.Scheduling;

/// <summary>
/// The program of one zone: the ordered list of entries and breaks that the
/// operator plays through with GO.
/// </summary>
/// <remarks>
/// Called "program" in the user interface. The code says run order to avoid a
/// clash with the application's <c>Program</c> entry point.
/// </remarks>
public sealed class RunOrder
{
    private readonly List<ProgramItem> _items = [];

    /// <summary>Creates an empty run order for a zone. Only the event creates run orders.</summary>
    internal RunOrder(ZoneId zoneId) => ZoneId = zoneId;

    /// <summary>Gets the zone this run order belongs to.</summary>
    public ZoneId ZoneId { get; }

    /// <summary>Gets the time of day the program starts, or <see langword="null"/> when not planned.</summary>
    public TimeOnly? StartTime { get; internal set; }

    /// <summary>
    /// Gets the time planned between two entries, for the next team to march
    /// on and the last to leave; added after every entry when times are planned.
    /// </summary>
    public TimeSpan Changeover { get; internal set; }

    /// <summary>Gets the lines in playing order.</summary>
    public IReadOnlyList<ProgramItem> Items => _items.AsReadOnly();

    /// <summary>Finds a line.</summary>
    /// <param name="itemId">The line to look for.</param>
    /// <returns>The line, or <see langword="null"/> if it is not in this run order.</returns>
    public ProgramItem? FindItem(ProgramItemId itemId) => _items.Find(item => item.Id == itemId);

    /// <summary>Gets whether the entry is scheduled in this run order.</summary>
    /// <param name="entryId">The entry to look for.</param>
    /// <returns><see langword="true"/> when one of the lines plays the entry.</returns>
    public bool Contains(EntryId entryId) => _items.Exists(item => item.EntryId == entryId);

    /// <summary>Inserts a line, or appends it when <paramref name="index"/> is <see langword="null"/>.</summary>
    internal void Insert(ProgramItem item, int? index) => _items.InsertOrAdd(item, index);

    /// <summary>Moves a line to a new position.</summary>
    internal bool Move(ProgramItemId itemId, int newIndex) => _items.Move(item => item.Id == itemId, newIndex);

    /// <summary>Removes a line.</summary>
    internal bool Remove(ProgramItemId itemId) => _items.RemoveAll(item => item.Id == itemId) > 0;

    /// <summary>Removes every line that plays the entry.</summary>
    internal void RemoveEntry(EntryId entryId) => _items.RemoveAll(item => item.EntryId == entryId);
}

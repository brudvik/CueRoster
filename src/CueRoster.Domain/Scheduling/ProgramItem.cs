namespace CueRoster.Domain.Scheduling;

/// <summary>What a line in a run order is.</summary>
public enum ProgramItemKind
{
    /// <summary>A team's entry: its tracks are played when the line is reached.</summary>
    Entry,

    /// <summary>A pause in the program, such as a break or the prize-giving.</summary>
    Break,
}

/// <summary>
/// One line in a zone's <see cref="RunOrder"/>: either a scheduled entry or a break.
/// </summary>
public sealed class ProgramItem
{
    private ProgramItem(ProgramItemId id, ProgramItemKind kind, EntryId? entryId, string? label)
    {
        Id = id;
        Kind = kind;
        EntryId = entryId;
        Label = label;
    }

    /// <summary>Gets the identifier.</summary>
    public ProgramItemId Id { get; }

    /// <summary>Gets whether this line is an entry or a break.</summary>
    public ProgramItemKind Kind { get; }

    /// <summary>Gets the scheduled entry; set only when <see cref="Kind"/> is <see cref="ProgramItemKind.Entry"/>.</summary>
    public EntryId? EntryId { get; }

    /// <summary>Gets the text of a break, for example "Lunch"; set only for breaks.</summary>
    public string? Label { get; internal set; }

    /// <summary>Gets how long a break lasts, for planning times; <see langword="null"/> when not given (and for entries).</summary>
    public TimeSpan? Duration { get; internal set; }

    /// <summary>Creates a line that plays an entry.</summary>
    internal static ProgramItem ForEntry(ProgramItemId id, EntryId entryId) =>
        new(id, ProgramItemKind.Entry, entryId, label: null);

    /// <summary>Creates a break line.</summary>
    internal static ProgramItem ForBreak(ProgramItemId id, string label) =>
        new(id, ProgramItemKind.Break, entryId: null, label);
}

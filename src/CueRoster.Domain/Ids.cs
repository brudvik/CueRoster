namespace CueRoster.Domain;

// Strongly typed identifiers. Using a distinct type per entity means a
// ZoneId can never be passed where a HallId is expected: the compiler
// catches the mix-up. Version 7 GUIDs sort by creation time, which keeps
// database indexes and logs in a natural order.

/// <summary>Identifies a competition event.</summary>
/// <param name="Value">The underlying GUID.</param>
public readonly record struct EventId(Guid Value)
{
    /// <summary>Creates a new, unique <see cref="EventId"/>.</summary>
    /// <returns>A new identifier.</returns>
    public static EventId New() => new(Guid.CreateVersion7());

    /// <inheritdoc />
    public override string ToString() => Value.ToString();
}

/// <summary>Identifies a hall.</summary>
/// <param name="Value">The underlying GUID.</param>
public readonly record struct HallId(Guid Value)
{
    /// <summary>Creates a new, unique <see cref="HallId"/>.</summary>
    /// <returns>A new identifier.</returns>
    public static HallId New() => new(Guid.CreateVersion7());

    /// <inheritdoc />
    public override string ToString() => Value.ToString();
}

/// <summary>Identifies a zone.</summary>
/// <param name="Value">The underlying GUID.</param>
public readonly record struct ZoneId(Guid Value)
{
    /// <summary>Creates a new, unique <see cref="ZoneId"/>.</summary>
    /// <returns>A new identifier.</returns>
    public static ZoneId New() => new(Guid.CreateVersion7());

    /// <inheritdoc />
    public override string ToString() => Value.ToString();
}

/// <summary>Identifies a team.</summary>
/// <param name="Value">The underlying GUID.</param>
public readonly record struct TeamId(Guid Value)
{
    /// <summary>Creates a new, unique <see cref="TeamId"/>.</summary>
    /// <returns>A new identifier.</returns>
    public static TeamId New() => new(Guid.CreateVersion7());

    /// <inheritdoc />
    public override string ToString() => Value.ToString();
}

/// <summary>Identifies an entry.</summary>
/// <param name="Value">The underlying GUID.</param>
public readonly record struct EntryId(Guid Value)
{
    /// <summary>Creates a new, unique <see cref="EntryId"/>.</summary>
    /// <returns>A new identifier.</returns>
    public static EntryId New() => new(Guid.CreateVersion7());

    /// <inheritdoc />
    public override string ToString() => Value.ToString();
}

/// <summary>Identifies a track.</summary>
/// <param name="Value">The underlying GUID.</param>
public readonly record struct TrackId(Guid Value)
{
    /// <summary>Creates a new, unique <see cref="TrackId"/>.</summary>
    /// <returns>A new identifier.</returns>
    public static TrackId New() => new(Guid.CreateVersion7());

    /// <inheritdoc />
    public override string ToString() => Value.ToString();
}

/// <summary>Identifies an item in a run order.</summary>
/// <param name="Value">The underlying GUID.</param>
public readonly record struct ProgramItemId(Guid Value)
{
    /// <summary>Creates a new, unique <see cref="ProgramItemId"/>.</summary>
    /// <returns>A new identifier.</returns>
    public static ProgramItemId New() => new(Guid.CreateVersion7());

    /// <inheritdoc />
    public override string ToString() => Value.ToString();
}

/// <summary>Identifies a favorite.</summary>
/// <param name="Value">The underlying GUID.</param>
public readonly record struct FavoriteId(Guid Value)
{
    /// <summary>Creates a new, unique <see cref="FavoriteId"/>.</summary>
    /// <returns>A new identifier.</returns>
    public static FavoriteId New() => new(Guid.CreateVersion7());

    /// <inheritdoc />
    public override string ToString() => Value.ToString();
}

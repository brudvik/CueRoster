namespace CueRoster.Domain;

/// <summary>
/// Shared validation helpers for domain rules. Each helper either returns a
/// clean value or throws a <see cref="DomainException"/> with a specific code.
/// </summary>
public static class Guard
{
    /// <summary>The longest name allowed for halls, zones, teams, entries, tracks and favorites.</summary>
    public const int MaxNameLength = 200;

    /// <summary>Validates and normalises a required name.</summary>
    /// <param name="value">The name as entered.</param>
    /// <param name="what">What is being named, for the developer message (for example "Hall").</param>
    /// <returns>The name with surrounding whitespace removed.</returns>
    /// <exception cref="DomainException">The name is empty or too long.</exception>
    public static string Name(string? value, string what)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            throw new DomainException(DomainErrorCode.NameRequired, $"{what} name is required.");
        }

        if (trimmed.Length > MaxNameLength)
        {
            throw new DomainException(
                DomainErrorCode.NameTooLong, $"{what} name is longer than {MaxNameLength} characters.");
        }

        return trimmed;
    }

    /// <summary>Validates an optional text: trims it and turns blank into <see langword="null"/>.</summary>
    /// <param name="value">The text as entered.</param>
    /// <param name="what">What the text describes, for the developer message.</param>
    /// <returns>The trimmed text, or <see langword="null"/> when blank.</returns>
    /// <exception cref="DomainException">The text is too long.</exception>
    public static string? OptionalName(string? value, string what) =>
        string.IsNullOrWhiteSpace(value) ? null : Name(value, what);

    /// <summary>The longest free text allowed, such as an announcement for the speaker.</summary>
    public const int MaxTextLength = 2000;

    /// <summary>Validates an optional free text, which may span lines: trims it and turns blank into <see langword="null"/>.</summary>
    /// <param name="value">The text as entered.</param>
    /// <param name="what">What the text is, for the developer message.</param>
    /// <returns>The trimmed text, or <see langword="null"/> when blank.</returns>
    /// <exception cref="DomainException">The text is longer than <see cref="MaxTextLength"/>.</exception>
    public static string? OptionalText(string? value, string what)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        return trimmed.Length <= MaxTextLength
            ? trimmed
            : throw new DomainException(DomainErrorCode.NameTooLong, $"{what} is longer than {MaxTextLength} characters.");
    }

    /// <summary>Throws when <paramref name="name"/> is already used by another item.</summary>
    /// <param name="existingNames">Names of the other items in the same place.</param>
    /// <param name="name">The new name, already normalised.</param>
    /// <param name="what">What is being named, for the developer message.</param>
    /// <exception cref="DomainException">The name is taken (case is ignored).</exception>
    public static void UniqueName(IEnumerable<string> existingNames, string name, string what)
    {
        if (existingNames.Contains(name, StringComparer.CurrentCultureIgnoreCase))
        {
            throw new DomainException(DomainErrorCode.DuplicateName, $"{what} '{name}' already exists.");
        }
    }

    /// <summary>The longest duration accepted: no track or entry lasts a day, and sums must not overflow.</summary>
    public static readonly TimeSpan MaxDuration = TimeSpan.FromHours(24);

    /// <summary>Validates that a duration is greater than zero and at most <see cref="MaxDuration"/>.</summary>
    /// <param name="value">The duration.</param>
    /// <param name="what">What the duration measures, for the developer message.</param>
    /// <returns>The same duration.</returns>
    /// <exception cref="DomainException">The duration is zero, negative or longer than a day.</exception>
    public static TimeSpan PositiveDuration(TimeSpan value, string what) =>
        value > TimeSpan.Zero && value <= MaxDuration
            ? value
            : throw new DomainException(DomainErrorCode.InvalidDuration, $"{what} must be longer than zero and at most a day.");

    /// <summary>Validates a position for inserting into or moving within a list.</summary>
    /// <param name="index">The position.</param>
    /// <param name="maxInclusive">The largest allowed position.</param>
    /// <exception cref="DomainException">The position is outside 0..<paramref name="maxInclusive"/>.</exception>
    public static void Index(int index, int maxInclusive)
    {
        if (index < 0 || index > maxInclusive)
        {
            throw new DomainException(
                DomainErrorCode.IndexOutOfRange, $"Position {index} is outside 0..{maxInclusive}.");
        }
    }

    /// <summary>Builds the exception for a reference to something that does not exist.</summary>
    /// <param name="what">What was looked for.</param>
    /// <param name="id">Its identifier.</param>
    /// <returns>The exception to throw.</returns>
    public static DomainException NotFound(string what, object id) =>
        new(DomainErrorCode.NotFound, $"{what} {id} was not found.");
}

namespace CueRoster.Domain;

/// <summary>
/// The kinds of domain rule that can be broken. The UI turns a code into a
/// translated message (resource key <c>Error_&lt;Code&gt;</c>), so the domain
/// stays free of user-facing text in any particular language.
/// </summary>
public enum DomainErrorCode
{
    /// <summary>An unspecified rule was broken.</summary>
    Unknown,

    /// <summary>A name is missing or only whitespace.</summary>
    NameRequired,

    /// <summary>A name is longer than <see cref="Guard.MaxNameLength"/> characters.</summary>
    NameTooLong,

    /// <summary>Another item in the same place already has this name.</summary>
    DuplicateName,

    /// <summary>The referenced item does not exist.</summary>
    NotFound,

    /// <summary>The entry is already in a run order.</summary>
    AlreadyScheduled,

    /// <summary>A position is outside the list.</summary>
    IndexOutOfRange,

    /// <summary>A duration is zero, negative or otherwise invalid.</summary>
    InvalidDuration,

    /// <summary>A track's start or end point is outside the music or in the wrong order.</summary>
    InvalidTrim,

    /// <summary>An audio file reference is malformed (for example a bad content hash).</summary>
    InvalidAudioAsset,

    /// <summary>The setup is locked for the show; unlock it to change it.</summary>
    SetupLocked,

    /// <summary>The program line is playing and cannot be removed now.</summary>
    ItemIsPlaying,

    /// <summary>There is nothing to undo or redo.</summary>
    NothingToUndo,

    /// <summary>No preview output (headphones) is chosen, or it is the show's own output.</summary>
    PreviewOutputNeeded,

    /// <summary>No warm-up output is chosen, or it is the show's own output.</summary>
    WarmUpOutputNeeded,

    /// <summary>The picture cannot be used as a logo (not a PNG, JPEG or WebP, too large or damaged).</summary>
    InvalidImage,

    /// <summary>The text is not a colour like #1425D4.</summary>
    InvalidColor,

    /// <summary>The document belongs to another event, so its changes cannot be brought into this one.</summary>
    OtherEvent,
}

/// <summary>
/// Thrown when an operation would break a domain rule. The aggregate is left
/// unchanged when this is thrown.
/// </summary>
public sealed class DomainException : Exception
{
    /// <summary>Creates an exception with an unknown code and a default message.</summary>
    public DomainException()
        : this(DomainErrorCode.Unknown, "A domain rule was broken.")
    {
    }

    /// <summary>Creates an exception with an unknown code.</summary>
    /// <param name="message">A developer-facing description in English.</param>
    public DomainException(string message)
        : this(DomainErrorCode.Unknown, message)
    {
    }

    /// <summary>Creates an exception with an unknown code that wraps another exception.</summary>
    /// <param name="message">A developer-facing description in English.</param>
    /// <param name="innerException">The underlying cause.</param>
    public DomainException(string message, Exception innerException)
        : base(message, innerException) => Code = DomainErrorCode.Unknown;

    /// <summary>Creates an exception for a specific broken rule.</summary>
    /// <param name="code">Which rule was broken; used by the UI to pick a translated message.</param>
    /// <param name="message">A developer-facing description in English, for logs.</param>
    public DomainException(DomainErrorCode code, string message)
        : base(message) => Code = code;

    /// <summary>Gets which rule was broken.</summary>
    public DomainErrorCode Code { get; }
}

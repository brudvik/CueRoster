using System.Globalization;

namespace CueRoster.Domain.Music;

/// <summary>
/// A reference to one music file, identified by its content rather than its path.
/// </summary>
/// <remarks>
/// <para>
/// The <see cref="ContentHash"/> (SHA-256 of the file bytes) is the file's identity.
/// Two teams submitting the same song share one stored file, and a file keeps its
/// identity when the event is copied to another PC or a different folder.
/// </para>
/// <para>
/// This is a value object: two assets with the same values are equal.
/// </para>
/// </remarks>
public sealed record AudioAsset
{
    /// <summary>Length of a SHA-256 hash written as hexadecimal.</summary>
    public const int HashLength = 64;

    /// <summary>Creates an audio asset reference.</summary>
    /// <param name="contentHash">SHA-256 of the file as 64 hexadecimal characters; stored in lower case.</param>
    /// <param name="fileName">The original file name, shown to the user.</param>
    /// <param name="duration">The playing time of the whole file.</param>
    /// <exception cref="DomainException">A value is missing or malformed.</exception>
    public AudioAsset(string contentHash, string fileName, TimeSpan duration)
    {
        if (contentHash is null || contentHash.Length != HashLength || !contentHash.All(char.IsAsciiHexDigit))
        {
            throw new DomainException(
                DomainErrorCode.InvalidAudioAsset, "Content hash must be 64 hexadecimal characters (SHA-256).");
        }

        ContentHash = contentHash.ToLower(CultureInfo.InvariantCulture);
        FileName = Guard.Name(fileName, "Audio file");
        Duration = Guard.PositiveDuration(duration, "Audio duration");
    }

    /// <summary>Gets the SHA-256 of the file, 64 lower-case hexadecimal characters.</summary>
    public string ContentHash { get; }

    /// <summary>Gets the original file name, for display.</summary>
    public string FileName { get; }

    /// <summary>Gets the playing time of the whole file.</summary>
    public TimeSpan Duration { get; }

    /// <summary>
    /// Gets how loud the file is, or <see langword="null"/> when not measured
    /// yet (files from older versions are measured when the event is opened).
    /// </summary>
    public Loudness? Loudness { get; init; }
}

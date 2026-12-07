using System.Globalization;
using CueRoster.Domain.Music;

namespace CueRoster.Domain.Branding;

/// <summary>
/// The organiser's logo for an event, printed on its reports. The picture is
/// stored like music: once, by its SHA-256 content hash, inside the document.
/// </summary>
public sealed record EventLogo
{
    /// <summary>Creates a logo.</summary>
    /// <param name="contentHash">The SHA-256 of the picture file, 64 hexadecimal characters.</param>
    /// <param name="fileName">The original file name, shown to the user.</param>
    /// <param name="accent">
    /// The colour picked from the logo when it was added (<c>#RRGGBB</c>), or
    /// <see langword="null"/> when the logo has no clear colour (black and white).
    /// </param>
    /// <exception cref="DomainException">The hash, name or colour is invalid.</exception>
    public EventLogo(string contentHash, string fileName, string? accent)
    {
        if (contentHash is null || contentHash.Length != AudioAsset.HashLength || !contentHash.All(char.IsAsciiHexDigit))
        {
            throw new DomainException(DomainErrorCode.InvalidImage, "Content hash must be 64 hexadecimal characters (SHA-256).");
        }

        ContentHash = contentHash.ToLower(CultureInfo.InvariantCulture);
        FileName = Guard.Name(fileName, "Logo file");
        Accent = accent is null ? null : BrandColor.Normalize(accent);
    }

    /// <summary>Gets the SHA-256 of the picture file, lower case.</summary>
    public string ContentHash { get; }

    /// <summary>Gets the original file name.</summary>
    public string FileName { get; }

    /// <summary>Gets the colour picked from the logo, if it has one.</summary>
    public string? Accent { get; }
}

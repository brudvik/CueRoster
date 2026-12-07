using System.Globalization;

namespace CueRoster.Domain.Branding;

/// <summary>Colours written as <c>#RRGGBB</c>, the way they are stored in an event.</summary>
public static class BrandColor
{
    /// <summary>CueRoster's own blue, used when an event has neither a logo colour nor a chosen colour.</summary>
    public const string Default = "#1425D4";

    /// <summary>Checks and normalises a colour to upper-case <c>#RRGGBB</c>.</summary>
    /// <param name="color">A colour such as <c>#1425d4</c> or <c>1425D4</c>.</param>
    /// <returns>The colour as <c>#RRGGBB</c>.</returns>
    /// <exception cref="DomainException">The text is not a six-digit hexadecimal colour.</exception>
    public static string Normalize(string color)
    {
        var digits = color?.Trim().TrimStart('#') ?? string.Empty;
        if (digits.Length != 6 || !digits.All(char.IsAsciiHexDigit))
        {
            throw new DomainException(DomainErrorCode.InvalidColor, $"'{color}' is not a colour like #1425D4.");
        }

        return "#" + digits.ToUpper(CultureInfo.InvariantCulture);
    }

    /// <summary>Gets whether a text is a colour <see cref="Normalize"/> accepts.</summary>
    /// <param name="color">The text to check.</param>
    /// <returns><see langword="true"/> for a colour like <c>#1425D4</c>.</returns>
    public static bool IsValid(string? color)
    {
        var digits = color?.Trim().TrimStart('#') ?? string.Empty;
        return digits.Length == 6 && digits.All(char.IsAsciiHexDigit);
    }
}

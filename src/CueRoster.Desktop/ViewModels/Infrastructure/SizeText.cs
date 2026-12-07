using System.Globalization;

namespace CueRoster.Desktop.ViewModels.Infrastructure;

/// <summary>
/// Shows a file size the way people read it, such as "412 MB" or "1,3 GB",
/// so the operator knows whether a document fits on a memory stick or in an e-mail.
/// </summary>
public static class SizeText
{
    private const double Kilo = 1024;

    /// <summary>Formats a size in bytes with the current culture's decimal separator.</summary>
    /// <param name="bytes">The size; negative values show as 0 KB.</param>
    /// <returns>The text, in KB, MB or GB.</returns>
    public static string Format(long bytes)
    {
        var culture = CultureInfo.CurrentCulture;
        var size = Math.Max(0, bytes);
        if (size < Kilo * Kilo)
        {
            // Even a tiny document shows as at least 1 KB: "0 KB" reads as an empty file.
            return string.Create(culture, $"{Math.Max(1, Math.Ceiling(size / Kilo)):0} KB");
        }

        if (size < Kilo * Kilo * Kilo)
        {
            var megabytes = size / (Kilo * Kilo);
            return megabytes < 10 ? string.Create(culture, $"{megabytes:0.0} MB") : string.Create(culture, $"{megabytes:0} MB");
        }

        return string.Create(culture, $"{size / (Kilo * Kilo * Kilo):0.0} GB");
    }

    /// <summary>Gets the size of a file as text, or <see langword="null"/> when it cannot be read.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The text, or <see langword="null"/>.</returns>
    public static string? OfFile(string path)
    {
        try
        {
            var file = new FileInfo(path);
            return file.Exists ? Format(file.Length) : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // The size is a courtesy: a file on a lost network share must not break the File page.
            return null;
        }
    }
}

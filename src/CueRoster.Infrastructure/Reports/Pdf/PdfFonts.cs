using System.Collections.Concurrent;
using System.Text;
using SkiaSharp;

namespace CueRoster.Infrastructure.Reports.Pdf;

/// <summary>The weights of the report font.</summary>
internal enum PdfWeight
{
    /// <summary>Body text.</summary>
    Regular,

    /// <summary>Names and labels.</summary>
    SemiBold,

    /// <summary>Numbers and emphasis.</summary>
    Bold,

    /// <summary>Titles and planned times.</summary>
    ExtraBold,
}

/// <summary>
/// The report font, Inter, built into the assembly so every computer prints
/// the same; the PDF embeds only the letters used.
/// </summary>
/// <remarks>
/// The built-in Inter is cut down to Latin (see Fonts/README.md), which
/// covers the Nordic and other European names. A name in another script (or
/// with an emoji) falls back to a system font that has the character, so it is
/// printed instead of an empty box.
/// </remarks>
internal static class PdfFonts
{
    private static readonly Lazy<SKTypeface>[] Faces =
    [
        new(() => Load("Inter-Regular.ttf")),
        new(() => Load("Inter-SemiBold.ttf")),
        new(() => Load("Inter-Bold.ttf")),
        new(() => Load("Inter-ExtraBold.ttf")),
    ];

    // Characters Inter lacks, mapped to a system font that has them (or null when none has).
    // By character and boldness: the first text to ask must not decide the weight for all later text.
    private static readonly ConcurrentDictionary<(int Codepoint, bool Bold), SKTypeface?> Fallbacks = new();

    /// <summary>Gets the typeface of a weight.</summary>
    /// <param name="weight">The weight.</param>
    /// <returns>The typeface.</returns>
    public static SKTypeface Face(PdfWeight weight) => Faces[(int)weight].Value;

    /// <summary>Splits text into runs that one typeface can draw: Inter where it can, a fallback where it cannot.</summary>
    /// <param name="text">The text.</param>
    /// <param name="weight">The preferred weight.</param>
    /// <returns>The runs in order.</returns>
    public static IEnumerable<(string Text, SKTypeface Face)> Runs(string text, PdfWeight weight)
    {
        var primary = Face(weight);
        var run = new StringBuilder();
        SKTypeface? current = null;
        foreach (var rune in text.EnumerateRunes())
        {
            var face = primary.GetGlyph(rune.Value) != 0 ? primary : Fallback(rune.Value, weight) ?? primary;
            if (current is not null && face != current)
            {
                yield return (run.ToString(), current);
                run.Clear();
            }

            current = face;
            run.Append(rune.ToString());
        }

        if (current is not null)
        {
            yield return (run.ToString(), current);
        }
    }

    private static SKTypeface? Fallback(int codepoint, PdfWeight weight) =>
        Fallbacks.GetOrAdd((codepoint, weight != PdfWeight.Regular), key =>
            SKFontManager.Default.MatchCharacter(null, key.Bold ? SKFontStyle.Bold : SKFontStyle.Normal, null, key.Codepoint));

    private static SKTypeface Load(string file)
    {
        // A missing resource would be a build mistake; the default font still prints the report.
        using var stream = typeof(PdfFonts).Assembly.GetManifestResourceStream("CueRoster.Fonts." + file);
        return (stream is null ? null : SKTypeface.FromStream(stream)) ?? SKTypeface.Default;
    }
}

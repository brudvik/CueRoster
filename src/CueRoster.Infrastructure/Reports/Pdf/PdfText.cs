using SkiaSharp;

namespace CueRoster.Infrastructure.Reports.Pdf;

/// <summary>A font choice: weight and size.</summary>
/// <param name="Weight">The weight.</param>
/// <param name="Size">The size in points.</param>
internal readonly record struct PdfFont(PdfWeight Weight, float Size)
{
    /// <summary>Gets the distance from the top of a line to its baseline.</summary>
    public float Ascent => Size * 0.97f;
}

/// <summary>
/// Measuring, fitting, wrapping and drawing text, with the font fallback of
/// <see cref="PdfFonts"/>.
/// </summary>
internal static class PdfText
{
    private const string Ellipsis = "…";

    /// <summary>Measures the width of a line.</summary>
    /// <param name="text">The text.</param>
    /// <param name="font">The font.</param>
    /// <returns>The width in points.</returns>
    public static float Width(string text, PdfFont font)
    {
        var width = 0f;
        foreach (var (run, face) in PdfFonts.Runs(text, font.Weight))
        {
            using var skFont = new SKFont(face, font.Size);
            width += skFont.MeasureText(run);
        }

        return width;
    }

    /// <summary>Draws a line with its top at <paramref name="top"/>.</summary>
    /// <param name="canvas">Where to draw.</param>
    /// <param name="text">The text.</param>
    /// <param name="x">The left edge (or the right edge when <paramref name="alignRight"/> is set).</param>
    /// <param name="top">The top of the line.</param>
    /// <param name="font">The font.</param>
    /// <param name="color">The colour.</param>
    /// <param name="alignRight">Whether <paramref name="x"/> is the right edge.</param>
    /// <returns>The width drawn.</returns>
    public static float Draw(SKCanvas canvas, string text, float x, float top, PdfFont font, SKColor color, bool alignRight = false)
    {
        var width = Width(text, font);
        var left = alignRight ? x - width : x;
        using var paint = PdfStyle.Fill(color);
        foreach (var (run, face) in PdfFonts.Runs(text, font.Weight))
        {
            using var skFont = new SKFont(face, font.Size) { Subpixel = true };
            canvas.DrawText(run, left, top + font.Ascent, SKTextAlign.Left, skFont, paint);
            left += skFont.MeasureText(run);
        }

        return width;
    }

    /// <summary>Shortens text with an ellipsis until it fits a width.</summary>
    /// <param name="text">The text.</param>
    /// <param name="font">The font.</param>
    /// <param name="maxWidth">The room available.</param>
    /// <returns>The text, shortened if needed.</returns>
    public static string Fit(string text, PdfFont font, float maxWidth)
    {
        if (Width(text, font) <= maxWidth)
        {
            return text;
        }

        // Halve the search space each step instead of removing one character at a time.
        int low = 0, high = text.Length;
        while (low < high)
        {
            var mid = (low + high + 1) / 2;
            if (Width(text[..mid].TrimEnd() + Ellipsis, font) <= maxWidth)
            {
                low = mid;
            }
            else
            {
                high = mid - 1;
            }
        }

        // Never cut a surrogate pair in half.
        if (low > 0 && char.IsHighSurrogate(text[low - 1]))
        {
            low--;
        }

        return low == 0 ? Ellipsis : text[..low].TrimEnd() + Ellipsis;
    }

    /// <summary>
    /// Wraps text into lines that fit a width, at spaces where possible and
    /// inside a word only when one word is wider than the line. Line breaks in
    /// the text are kept.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="font">The font.</param>
    /// <param name="maxWidth">The width of a line.</param>
    /// <param name="maxLines">The most lines to return; the last is shortened with an ellipsis when there is more.</param>
    /// <returns>The lines.</returns>
    public static IReadOnlyList<string> Wrap(string text, PdfFont font, float maxWidth, int maxLines = int.MaxValue)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            // One line more than shown is enough to know an ellipsis is needed.
            if (lines.Count > maxLines)
            {
                break;
            }

            var line = string.Empty;
            foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = line.Length == 0 ? word : line + " " + word;
                if (Width(candidate, font) <= maxWidth)
                {
                    line = candidate;
                    continue;
                }

                if (line.Length > 0)
                {
                    lines.Add(line);
                }

                line = BreakLongWord(word, font, maxWidth, lines);
            }

            lines.Add(line);
        }

        if (lines.Count > maxLines)
        {
            var kept = lines.Take(maxLines).ToList();
            kept[^1] = Fit(kept[^1] + Ellipsis, font, maxWidth);
            return kept;
        }

        return lines;
    }

    // Splits a word wider than the line into pieces; returns the last piece as the start of the next line.
    // The longest piece that fits is found by halving, as in Fit: trying one character less at a time
    // made a long word without spaces (a pasted link, say) take seconds to print.
    private static string BreakLongWord(string word, PdfFont font, float maxWidth, List<string> lines)
    {
        var rest = word;
        while (rest.Length > 1 && Width(rest, font) > maxWidth)
        {
            int low = 1, high = rest.Length - 1;
            while (low < high)
            {
                var mid = (low + high + 1) / 2;
                if (Width(rest[..mid], font) <= maxWidth)
                {
                    low = mid;
                }
                else
                {
                    high = mid - 1;
                }
            }

            // Never cut a surrogate pair in half: keep it whole on one side.
            var take = low;
            if (char.IsHighSurrogate(rest[take - 1]))
            {
                take = take > 1 ? take - 1 : Math.Min(2, rest.Length);
            }

            lines.Add(rest[..take]);
            rest = rest[take..];
        }

        return rest;
    }
}

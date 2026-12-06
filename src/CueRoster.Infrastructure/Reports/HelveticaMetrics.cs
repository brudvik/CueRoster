namespace CueRoster.Infrastructure.Reports;

/// <summary>
/// Character widths of Helvetica (one of the 14 fonts every PDF reader has
/// built in), in thousandths of the font size, from Adobe's published font
/// metrics. Used to fit text in columns; the PDF itself needs no widths.
/// </summary>
internal static class HelveticaMetrics
{
    private const string Ascii =
        " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~";

    private static readonly int[] AsciiWidths =
    [
        278, 278, 355, 556, 556, 889, 667, 191, 333, 333, 389, 584, 278, 333, 278, 278,
        556, 556, 556, 556, 556, 556, 556, 556, 556, 556, 278, 278, 584, 584, 584, 556,
        1015, 667, 667, 722, 722, 667, 611, 778, 722, 278, 500, 667, 556, 833, 722, 778,
        667, 778, 722, 667, 611, 722, 667, 944, 667, 667, 611, 278, 278, 278, 469, 556,
        333, 556, 556, 500, 556, 556, 278, 556, 556, 222, 222, 500, 222, 833, 556, 556,
        556, 556, 333, 500, 278, 556, 500, 722, 500, 500, 500, 334, 260, 334, 584,
    ];

    // Letters used in Norwegian and its neighbours, and a few common signs.
    private static readonly Dictionary<char, int> Extra = new()
    {
        ['æ'] = 889, ['Æ'] = 1000, ['ø'] = 611, ['Ø'] = 778, ['å'] = 556, ['Å'] = 667,
        ['ä'] = 556, ['Ä'] = 667, ['ö'] = 556, ['Ö'] = 778, ['ü'] = 556, ['Ü'] = 722,
        ['é'] = 556, ['É'] = 667, ['è'] = 556, ['–'] = 556, ['—'] = 1000, ['·'] = 278,
        ['…'] = 1000, ['«'] = 556, ['»'] = 556, ['’'] = 222, ['‘'] = 222, ['“'] = 333, ['”'] = 333,
    };

    /// <summary>Gets the width of a text in points.</summary>
    /// <param name="text">The text.</param>
    /// <param name="size">The font size in points.</param>
    /// <param name="bold">Whether it is set in bold (about 5 % wider; close enough to fit columns).</param>
    /// <returns>The width.</returns>
    public static double Width(string text, double size, bool bold = false)
    {
        double units = 0;
        foreach (var c in text)
        {
            var index = Ascii.IndexOf(c, StringComparison.Ordinal);
            units += index >= 0 ? AsciiWidths[index] : Extra.GetValueOrDefault(c, 556);
        }

        return units * size / 1000 * (bold ? 1.05 : 1.0);
    }

    /// <summary>Breaks a text into lines that fit a width, at spaces and at the text's own line breaks.</summary>
    /// <param name="text">The text.</param>
    /// <param name="size">The font size.</param>
    /// <param name="width">The width available, in points.</param>
    /// <returns>The lines; a word longer than a line is shortened with "…".</returns>
    public static IReadOnlyList<string> Wrap(string text, double size, double width)
    {
        var lines = new List<string>();
        foreach (var paragraph in text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            var line = string.Empty;
            foreach (var word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var candidate = line.Length == 0 ? word : $"{line} {word}";
                if (Width(candidate, size) <= width)
                {
                    line = candidate;
                    continue;
                }

                if (line.Length > 0)
                {
                    lines.Add(line);
                }

                line = Fit(word, size, width);
            }

            lines.Add(line);
        }

        return lines;
    }

    /// <summary>Shortens a text with "…" so it fits in a width.</summary>
    /// <param name="text">The text.</param>
    /// <param name="size">The font size.</param>
    /// <param name="width">The width available, in points.</param>
    /// <param name="bold">Whether it is bold.</param>
    /// <returns>The text, shortened if needed.</returns>
    public static string Fit(string text, double size, double width, bool bold = false)
    {
        if (Width(text, size, bold) <= width)
        {
            return text;
        }

        var end = text.Length;
        while (end > 0 && Width(string.Concat(text.AsSpan(0, end), "…"), size, bold) > width)
        {
            end--;
        }

        return end == 0 ? string.Empty : string.Concat(text.AsSpan(0, end).TrimEnd(), "…");
    }
}

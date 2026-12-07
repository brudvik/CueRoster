using System.Globalization;
using SkiaSharp;

namespace CueRoster.Infrastructure.Reports.Pdf;

/// <summary>
/// The look of the printed reports: page size, colours and fonts. Sizes are
/// PDF points (1/72 inch) on A4 paper.
/// </summary>
/// <remarks>
/// The colours are those of the app's light theme. Everything that matters
/// (a warning, a break) is also told apart by an icon, weight or shape, so a
/// report still reads when printed in black and white on a hall office laser.
/// </remarks>
internal static class PdfStyle
{
    /// <summary>A4 width in points.</summary>
    public const float PageWidth = 595.28f;

    /// <summary>A4 height in points.</summary>
    public const float PageHeight = 841.89f;

    /// <summary>The left and right margin.</summary>
    public const float Margin = 42f;

    /// <summary>The width between the margins.</summary>
    public const float ContentWidth = PageWidth - (2 * Margin);

    /// <summary>The height of the coloured band at the top of every page.</summary>
    public const float TopBand = 6f;

    /// <summary>Where the body must end, above the footer.</summary>
    public const float BodyBottom = PageHeight - 58f;

    /// <summary>Body text.</summary>
    public static readonly SKColor Ink = SKColor.Parse("#1D1F33");

    /// <summary>Secondary text: about 6:1 against white, so it still prints clearly.</summary>
    public static readonly SKColor Muted = SKColor.Parse("#5B5F77");

    /// <summary>Text between ink and muted, such as music lines.</summary>
    public static readonly SKColor Subtle = SKColor.Parse("#3D4059");

    /// <summary>Text of rows that did not happen, such as an entry not played.</summary>
    public static readonly SKColor Faded = SKColor.Parse("#6B6F87");

    /// <summary>Lines between rows.</summary>
    public static readonly SKColor Line = SKColor.Parse("#DCDEE8");

    /// <summary>The outline of tags.</summary>
    public static readonly SKColor TagBorder = SKColor.Parse("#C9CCDA");

    /// <summary>The dashed outline of breaks in the speaker's script.</summary>
    public static readonly SKColor Dash = SKColor.Parse("#9A9EB5");

    /// <summary>The background of figure tiles and notes.</summary>
    public static readonly SKColor Tile = SKColor.Parse("#F4F5FA");

    /// <summary>Warnings, such as music longer than the maximum time.</summary>
    public static readonly SKColor Warning = SKColor.Parse("#A35A00");

    /// <summary>The background of warning rows.</summary>
    public static readonly SKColor WarningSoft = SKColor.Parse("#FFF3E0");

    /// <summary>Gets a fill paint.</summary>
    /// <param name="color">The colour.</param>
    /// <returns>A new paint; dispose it.</returns>
    public static SKPaint Fill(SKColor color) => new() { Color = color, IsAntialias = true, Style = SKPaintStyle.Fill };

    /// <summary>Gets a stroke paint.</summary>
    /// <param name="color">The colour.</param>
    /// <param name="width">The line width.</param>
    /// <returns>A new paint; dispose it.</returns>
    public static SKPaint Stroke(SKColor color, float width) =>
        new() { Color = color, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = width, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };

    /// <summary>Upper-cases a label (for column headers and the kicker line).</summary>
    /// <param name="text">The label.</param>
    /// <returns>The label in capitals.</returns>
    public static string Caps(string text) => text.ToUpper(CultureInfo.CurrentCulture);
}

/// <summary>The event's colour, made safe for text on white paper.</summary>
internal sealed class PdfAccent
{
    /// <summary>Creates the colours from the event's colour.</summary>
    /// <param name="hex">The colour, <c>#RRGGBB</c>.</param>
    public PdfAccent(string hex)
    {
        var color = SKColor.TryParse(hex, out var parsed) ? parsed : SKColor.Parse(Domain.Branding.BrandColor.Default);
        Band = color;
        Text = Readable(color);
        Soft = Mix(SKColors.White, color, 0.09f);
    }

    /// <summary>Gets the colour as chosen, for the band at the top of the page.</summary>
    public SKColor Band { get; }

    /// <summary>Gets the colour darkened where needed, so text and white-on-colour labels read (4.5:1 against white).</summary>
    public SKColor Text { get; }

    /// <summary>Gets a pale tint for backgrounds, such as breaks.</summary>
    public SKColor Soft { get; }

    /// <summary>Darkens a colour step by step until it reaches 4.5:1 against white.</summary>
    /// <param name="color">The colour.</param>
    /// <returns>The colour, or a darker shade of it.</returns>
    internal static SKColor Readable(SKColor color)
    {
        var current = color;
        for (var i = 0; i < 20 && Contrast(current) < 4.5; i++)
        {
            current = Mix(current, SKColors.Black, 0.12f);
        }

        return current;
    }

    /// <summary>Gets the WCAG contrast ratio of a colour against white.</summary>
    /// <param name="color">The colour.</param>
    /// <returns>The ratio, 1 to 21.</returns>
    internal static double Contrast(SKColor color) => 1.05 / (Luminance(color) + 0.05);

    private static double Luminance(SKColor c) =>
        (0.2126 * Linear(c.Red)) + (0.7152 * Linear(c.Green)) + (0.0722 * Linear(c.Blue));

    private static double Linear(byte channel)
    {
        var v = channel / 255.0;
        return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
    }

    private static SKColor Mix(SKColor from, SKColor to, float amount) =>
        new(
            (byte)(from.Red + ((to.Red - from.Red) * amount)),
            (byte)(from.Green + ((to.Green - from.Green) * amount)),
            (byte)(from.Blue + ((to.Blue - from.Blue) * amount)));
}

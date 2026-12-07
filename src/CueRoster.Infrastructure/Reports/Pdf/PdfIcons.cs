using SkiaSharp;

namespace CueRoster.Infrastructure.Reports.Pdf;

/// <summary>
/// The few line icons the reports use, drawn as vector paths on a 24-unit
/// grid (stroke style, like the app's icons) so they stay sharp in print.
/// </summary>
internal static class PdfIcons
{
    /// <summary>A triangle with an exclamation mark: something needs attention.</summary>
    public const string Warning = "M12 3 2 21h20z M12 10v5 M12 18v.01";

    /// <summary>A cup: a break.</summary>
    public const string Break = "M4 9h13v5a5 5 0 0 1-5 5H9a5 5 0 0 1-5-5z M17 11h1.5a2.5 2.5 0 0 1 0 5H17 M8 3v3 M12 3v3";

    /// <summary>A note: music.</summary>
    public const string Music = "M9 18V5l12-2v13 M3 18a3 3 0 1 0 6 0a3 3 0 1 0-6 0 M15 16a3 3 0 1 0 6 0a3 3 0 1 0-6 0";

    /// <summary>A circle with an i: information.</summary>
    public const string Info = "M3 12a9 9 0 1 0 18 0a9 9 0 1 0-18 0 M12 11v6 M12 7.5v.01";

    /// <summary>Draws an icon in a square.</summary>
    /// <param name="canvas">Where to draw.</param>
    /// <param name="pathData">One of the icon constants.</param>
    /// <param name="x">The left edge.</param>
    /// <param name="y">The top edge.</param>
    /// <param name="size">The width and height.</param>
    /// <param name="color">The colour.</param>
    public static void Draw(SKCanvas canvas, string pathData, float x, float y, float size, SKColor color)
    {
        using var path = SKPath.ParseSvgPathData(pathData);
        if (path is null)
        {
            return;
        }

        var scale = size / 24f;
        canvas.Save();
        canvas.Translate(x, y);
        canvas.Scale(scale);

        // The stroke width is in grid units, so it scales with the icon: about 2.2 units reads well from 8 to 16 points.
        using var paint = PdfStyle.Stroke(color, 2.2f);
        canvas.DrawPath(path, paint);
        canvas.Restore();
    }
}

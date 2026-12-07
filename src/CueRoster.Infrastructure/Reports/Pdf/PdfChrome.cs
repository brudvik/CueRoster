using CueRoster.Application.Reports;
using SkiaSharp;

namespace CueRoster.Infrastructure.Reports.Pdf;

/// <summary>
/// What surrounds the body on every page: the coloured band, the heading
/// with the logo, the figure tiles and the footer.
/// </summary>
/// <param name="report">The report.</param>
/// <param name="logo">The organiser's logo, or CueRoster's.</param>
/// <param name="mark">CueRoster's small mark for the footer, if available.</param>
internal sealed class PdfChrome(Report report, SKImage? logo, SKImage? mark)
{
    private static readonly PdfFont Kicker = new(PdfWeight.SemiBold, 8.5f);
    private static readonly PdfFont Title = new(PdfWeight.ExtraBold, 21f);
    private static readonly PdfFont Subtitle = new(PdfWeight.Regular, 10f);
    private static readonly PdfFont StatLabel = new(PdfWeight.Regular, 7.5f);
    private static readonly PdfFont StatValue = new(PdfWeight.Bold, 13f);
    private static readonly PdfFont Small = new(PdfWeight.Regular, 7.5f);
    private static readonly PdfFont SmallBold = new(PdfWeight.Bold, 7.5f);
    private const float StatHeight = 38f, StatGap = 7f;
    private const float LogoMaxWidth = 150f, LogoMaxHeight = 46f;

    /// <summary>Gets where the body starts on the first page.</summary>
    public float FirstBodyTop => FullHeadingBottom + 16f + (report.Stats.Count > 0 ? StatHeight + 16f : 0f);

    /// <summary>Gets where the body starts on the following pages.</summary>
    public static float OtherBodyTop => PdfStyle.TopBand + 24f + 22f + 14f;

    private static float FullHeadingBottom => PdfStyle.TopBand + 26f + 60f;

    /// <summary>Draws the band, the full heading and the figure tiles of the first page.</summary>
    /// <param name="context">The page.</param>
    public void DrawFirst(PdfContext context)
    {
        var canvas = context.Canvas;
        DrawBand(context);
        var top = PdfStyle.TopBand + 26f;
        var logoBox = DrawLogo(canvas, PdfStyle.PageWidth - PdfStyle.Margin, top + 2, LogoMaxWidth, LogoMaxHeight);
        var textWidth = PdfStyle.ContentWidth - logoBox - (logoBox > 0 ? 20f : 0f);

        PdfText.Draw(canvas, PdfText.Fit(PdfStyle.Caps(report.Heading.Kicker), Kicker, textWidth), PdfStyle.Margin, top, Kicker, context.Accent.Text);
        PdfText.Draw(canvas, PdfText.Fit(report.Heading.Title, Title, textWidth), PdfStyle.Margin, top + 15f, Title, PdfStyle.Ink);
        PdfText.Draw(canvas, PdfText.Fit(report.Heading.Subtitle, Subtitle, textWidth), PdfStyle.Margin, top + 44f, Subtitle, PdfStyle.Muted);

        if (report.Stats.Count > 0)
        {
            DrawStats(canvas, FullHeadingBottom + 16f);
        }
    }

    /// <summary>Draws the band and a one-line heading on the following pages.</summary>
    /// <param name="context">The page.</param>
    public void DrawOther(PdfContext context)
    {
        var canvas = context.Canvas;
        DrawBand(context);
        var top = PdfStyle.TopBand + 24f;
        var logoBox = DrawLogo(canvas, PdfStyle.PageWidth - PdfStyle.Margin, top - 2, 80f, 18f);
        var width = PdfStyle.ContentWidth - logoBox - 16f;
        var kicker = PdfStyle.Caps(report.Heading.Kicker);
        var drawn = PdfText.Draw(canvas, PdfText.Fit(kicker, Kicker, width / 2), PdfStyle.Margin, top + 2, Kicker, context.Accent.Text);
        PdfText.Draw(canvas, PdfText.Fit("·  " + report.Heading.Title, Subtitle, width - drawn - 8), PdfStyle.Margin + drawn + 8, top + 1, Subtitle, PdfStyle.Muted);

        using var rule = PdfStyle.Stroke(PdfStyle.Ink, 1.25f);
        canvas.DrawLine(PdfStyle.Margin, top + 22f, PdfStyle.PageWidth - PdfStyle.Margin, top + 22f, rule);
    }

    /// <summary>Draws the footer: made with CueRoster, when printed and the page number.</summary>
    /// <param name="context">The page.</param>
    /// <param name="page">The page number, from 1.</param>
    /// <param name="count">How many pages there are.</param>
    public void DrawFooter(PdfContext context, int page, int count)
    {
        var canvas = context.Canvas;
        var line = PdfStyle.PageHeight - 46f;
        using (var rule = PdfStyle.Stroke(PdfStyle.Line, 0.75f))
        {
            canvas.DrawLine(PdfStyle.Margin, line, PdfStyle.PageWidth - PdfStyle.Margin, line, rule);
        }

        var top = line + 12f;
        var x = PdfStyle.Margin;
        if (mark is not null)
        {
            canvas.DrawImage(mark, SKRect.Create(x, top - 1.5f, 11f, 11f), new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
            x += 16f;
        }

        x += PdfText.Draw(canvas, report.Footer.MadeWith + " ", x, top, Small, PdfStyle.Muted);
        x += PdfText.Draw(canvas, "CueRoster", x, top, SmallBold, PdfStyle.Ink);
        PdfText.Draw(canvas, " · github.com/brudvik/CueRoster", x, top, Small, PdfStyle.Muted);

        var pageText = string.Format(System.Globalization.CultureInfo.CurrentCulture, report.Footer.PageFormat, page, count);
        PdfText.Draw(canvas, $"{report.Footer.Printed} · {pageText}", PdfStyle.PageWidth - PdfStyle.Margin, top, Small, PdfStyle.Muted, alignRight: true);
    }

    private static void DrawBand(PdfContext context)
    {
        using var band = PdfStyle.Fill(context.Accent.Band);
        context.Canvas.DrawRect(0, 0, PdfStyle.PageWidth, PdfStyle.TopBand, band);
    }

    // Draws the logo right-aligned within a box, keeping its shape; returns the width used.
    private float DrawLogo(SKCanvas canvas, float right, float top, float maxWidth, float maxHeight)
    {
        if (logo is null || logo.Width == 0 || logo.Height == 0)
        {
            return 0;
        }

        var scale = Math.Min(maxWidth / logo.Width, maxHeight / logo.Height);
        var width = logo.Width * scale;
        var height = logo.Height * scale;
        var rect = SKRect.Create(right - width, top + ((maxHeight - height) / 2), width, height);
        canvas.DrawImage(logo, rect, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        return width;
    }

    private void DrawStats(SKCanvas canvas, float top)
    {
        var count = report.Stats.Count;
        var width = (PdfStyle.ContentWidth - (StatGap * (count - 1))) / count;
        using var tile = PdfStyle.Fill(PdfStyle.Tile);
        for (var i = 0; i < count; i++)
        {
            var stat = report.Stats[i];
            var left = PdfStyle.Margin + (i * (width + StatGap));
            canvas.DrawRoundRect(SKRect.Create(left, top, width, StatHeight), 6f, 6f, tile);
            PdfText.Draw(canvas, PdfText.Fit(stat.Label, StatLabel, width - 20), left + 10, top + 6.5f, StatLabel, PdfStyle.Muted);
            PdfText.Draw(canvas, PdfText.Fit(stat.Value, StatValue, width - 20), left + 10, top + 18f, StatValue,
                stat.Warning ? PdfStyle.Warning : PdfStyle.Ink);
        }
    }
}

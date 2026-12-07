using SkiaSharp;

namespace CueRoster.Infrastructure.Reports.Pdf;

/// <summary>A line under the table explaining the warning sign.</summary>
/// <param name="text">The explanation.</param>
internal sealed class LegendBlock(string text) : PdfBlock
{
    private static readonly PdfFont Font = new(PdfWeight.Regular, 8f);

    /// <inheritdoc />
    public override float Height => 20f;

    /// <inheritdoc />
    public override void Draw(PdfContext context, float top)
    {
        var x = PdfStyle.Margin + TableLayout.Inset;
        PdfIcons.Draw(context.Canvas, PdfIcons.Warning, x, top + 8f, 8.5f, PdfStyle.Warning);
        PdfText.Draw(context.Canvas, PdfText.Fit(text, Font, PdfStyle.ContentWidth - 20f), x + 13f, top + 7.5f, Font, PdfStyle.Muted);
    }
}

/// <summary>A note in a soft box with an information sign, such as where the times come from.</summary>
internal sealed class NoticeBlock : PdfBlock
{
    private static readonly PdfFont Font = new(PdfWeight.Regular, 9f);
    private const float Padding = 9f, Line = 13.5f;
    private static readonly float TextWidth = PdfStyle.ContentWidth - (2 * Padding) - 18f;
    private readonly IReadOnlyList<string> _lines;

    /// <summary>Measures a note.</summary>
    /// <param name="text">The note.</param>
    public NoticeBlock(string text)
    {
        _lines = PdfText.Wrap(text, Font, TextWidth, maxLines: 12);
        Height = (2 * Padding) + (_lines.Count * Line);
    }

    /// <inheritdoc />
    public override float Height { get; }

    /// <inheritdoc />
    public override float SpaceBefore => 14f;

    /// <inheritdoc />
    public override void Draw(PdfContext context, float top)
    {
        var canvas = context.Canvas;
        using (var tile = PdfStyle.Fill(PdfStyle.Tile))
        {
            canvas.DrawRoundRect(SKRect.Create(PdfStyle.Margin, top, PdfStyle.ContentWidth, Height), 7f, 7f, tile);
        }

        PdfIcons.Draw(canvas, PdfIcons.Info, PdfStyle.Margin + Padding, top + Padding + 0.5f, 11f, PdfStyle.Subtle);
        var y = top + Padding;
        foreach (var line in _lines)
        {
            PdfText.Draw(canvas, line, PdfStyle.Margin + Padding + 18f, y + 1f, Font, PdfStyle.Subtle);
            y += Line;
        }
    }
}

/// <summary>Lines to sign on, two per row, each with its caption underneath.</summary>
/// <param name="captions">The captions, such as "Sound operator".</param>
internal sealed class SignatureBlock(IReadOnlyList<string> captions) : PdfBlock
{
    private static readonly PdfFont Font = new(PdfWeight.Regular, 8f);
    private const float RowHeight = 48f, Gap = 30f;

    /// <inheritdoc />
    public override float Height => RowHeight * ((captions.Count + 1) / 2);

    /// <inheritdoc />
    public override float SpaceBefore => 22f;

    /// <inheritdoc />
    public override void Draw(PdfContext context, float top)
    {
        var width = (PdfStyle.ContentWidth - Gap) / 2;
        using var line = PdfStyle.Stroke(PdfStyle.Ink, 0.75f);
        for (var i = 0; i < captions.Count; i++)
        {
            var left = PdfStyle.Margin + ((i % 2) * (width + Gap));
            var y = top + ((i / 2) * RowHeight) + 28f;
            context.Canvas.DrawLine(left, y, left + width, y, line);
            PdfText.Draw(context.Canvas, PdfText.Fit(captions[i], Font, width), left, y + 5f, Font, PdfStyle.Muted);
        }
    }
}

using CueRoster.Application.Reports;
using SkiaSharp;

namespace CueRoster.Infrastructure.Reports.Pdf;

/// <summary>Where each column of a table starts and how wide it is.</summary>
internal sealed class TableLayout
{
    /// <summary>The room at the left and right of a row, inside the margins.</summary>
    public const float Inset = 6f;

    private const float Gap = 8f;

    /// <summary>Spreads the columns over the page width by their weights.</summary>
    /// <param name="columns">The columns.</param>
    public TableLayout(IReadOnlyList<ReportColumn> columns)
    {
        Columns = columns;
        var available = PdfStyle.ContentWidth - (2 * Inset) - (Gap * Math.Max(0, columns.Count - 1));
        var total = columns.Sum(c => Math.Max(0.01, c.Weight));
        var x = PdfStyle.Margin + Inset;
        var lefts = new float[columns.Count];
        var widths = new float[columns.Count];
        for (var i = 0; i < columns.Count; i++)
        {
            lefts[i] = x;
            widths[i] = (float)(available * Math.Max(0.01, columns[i].Weight) / total);
            x += widths[i] + Gap;
        }

        Lefts = lefts;
        Widths = widths;
    }

    /// <summary>Gets the columns.</summary>
    public IReadOnlyList<ReportColumn> Columns { get; }

    /// <summary>Gets the left edge of each column.</summary>
    public IReadOnlyList<float> Lefts { get; }

    /// <summary>Gets the width of each column.</summary>
    public IReadOnlyList<float> Widths { get; }

    /// <summary>Gets the x to draw from: the left edge, or the right edge for right-aligned columns.</summary>
    /// <param name="column">The column index.</param>
    /// <returns>The x.</returns>
    public float Anchor(int column) =>
        Columns[column].Align == ColumnAlign.Right ? Lefts[column] + Widths[column] : Lefts[column];
}

/// <summary>The table header: small capitals over a firm rule. Repeated on every page of the table.</summary>
/// <param name="layout">The columns.</param>
internal sealed class TableHeaderBlock(TableLayout layout) : PdfBlock
{
    private static readonly PdfFont Font = new(PdfWeight.SemiBold, 7f);

    /// <inheritdoc />
    public override float Height => 21f;

    /// <inheritdoc />
    public override void Draw(PdfContext context, float top)
    {
        for (var i = 0; i < layout.Columns.Count; i++)
        {
            var text = PdfText.Fit(PdfStyle.Caps(layout.Columns[i].Header), Font, layout.Widths[i]);
            PdfText.Draw(context.Canvas, text, layout.Anchor(i), top + 4f, Font, PdfStyle.Muted, layout.Columns[i].Align == ColumnAlign.Right);
        }

        using var rule = PdfStyle.Stroke(PdfStyle.Ink, 1.25f);
        context.Canvas.DrawLine(PdfStyle.Margin, top + Height - 3f, PdfStyle.PageWidth - PdfStyle.Margin, top + Height - 3f, rule);
    }
}

/// <summary>
/// One table row: a main line per cell, an optional smaller second line
/// (such as the club) and an optional note across the width.
/// </summary>
internal sealed class TableRowBlock : PdfBlock
{
    private static readonly PdfFont Main = new(PdfWeight.Regular, 9.25f);
    private static readonly PdfFont Detail = new(PdfWeight.Regular, 8f);
    private static readonly PdfFont Note = new(PdfWeight.Regular, 8.25f);
    private static readonly PdfFont Tag = new(PdfWeight.Regular, 7.5f);
    private const float Padding = 6.5f, MainLine = 12f, DetailLine = 10.5f, NoteLine = 11f;

    private readonly TableLayout _layout;
    private readonly ReportRow _row;
    private readonly bool _hasDetail;
    private readonly IReadOnlyList<string> _note;

    /// <summary>Measures a row.</summary>
    /// <param name="layout">The columns.</param>
    /// <param name="row">The row.</param>
    public TableRowBlock(TableLayout layout, ReportRow row)
    {
        _layout = layout;
        _row = row;
        _hasDetail = row.Details?.Any(d => !string.IsNullOrEmpty(d)) == true;
        _note = string.IsNullOrWhiteSpace(row.Note)
            ? []
            : PdfText.Wrap(row.Note, Note, PdfStyle.ContentWidth - (2 * TableLayout.Inset), maxLines: 30);
        Height = (2 * Padding) + MainLine + (_hasDetail ? DetailLine : 0) + (_note.Count * NoteLine) + (_note.Count > 0 ? 2f : 0);
    }

    /// <inheritdoc />
    public override float Height { get; }

    /// <inheritdoc />
    public override bool IsTableRow => true;

    /// <inheritdoc />
    public override void Draw(PdfContext context, float top)
    {
        var canvas = context.Canvas;
        if (_row.Style == RowStyle.Warning)
        {
            using var soft = PdfStyle.Fill(PdfStyle.WarningSoft);
            canvas.DrawRect(PdfStyle.Margin, top, PdfStyle.ContentWidth, Height, soft);
        }

        var y = top + Padding;
        for (var i = 0; i < _layout.Columns.Count && i < _row.Cells.Count; i++)
        {
            DrawCell(context, i, y);
        }

        y += MainLine + (_hasDetail ? DetailLine : 0) + 2f;
        foreach (var line in _note)
        {
            PdfText.Draw(canvas, line, PdfStyle.Margin + TableLayout.Inset, y, Note, PdfStyle.Muted);
            y += NoteLine;
        }

        using var rule = PdfStyle.Stroke(PdfStyle.Line, 0.75f);
        canvas.DrawLine(PdfStyle.Margin, top + Height, PdfStyle.PageWidth - PdfStyle.Margin, top + Height, rule);
    }

    private void DrawCell(PdfContext context, int i, float top)
    {
        var column = _layout.Columns[i];
        var text = _row.Cells[i];
        var right = column.Align == ColumnAlign.Right;
        var width = _layout.Widths[i];
        var warn = column.MarksWarning && _row.Style == RowStyle.Warning;
        var (font, color) = Look(column.Style, context.Accent);
        if (warn)
        {
            (font, color) = (font with { Weight = PdfWeight.Bold }, PdfStyle.Warning);
        }
        else if (_row.Style == RowStyle.Muted)
        {
            color = PdfStyle.Faded;
        }

        if (warn)
        {
            // The sign tells the row apart without colour, for black and white printing.
            var signX = right ? _layout.Anchor(i) - PdfText.Width(text, font) - 11f : _layout.Lefts[i];
            PdfIcons.Draw(context.Canvas, PdfIcons.Warning, signX, top + 1f, 8.5f, PdfStyle.Warning);
            width -= 11f;
        }

        var x = warn && !right ? _layout.Lefts[i] + 11f : _layout.Anchor(i);
        if (column.Style == ColumnStyle.Tag && text.Length > 0)
        {
            DrawTag(context.Canvas, PdfText.Fit(text, Tag, width - 10f), x, top);
        }
        else
        {
            PdfText.Draw(context.Canvas, PdfText.Fit(text, font, width), x, top, font, color, right);
        }

        if (_row.Details is { } details && i < details.Count && details[i] is { Length: > 0 } detail)
        {
            PdfText.Draw(context.Canvas, PdfText.Fit(detail, Detail, width), x, top + MainLine, Detail, PdfStyle.Muted, right);
        }
    }

    private static (PdfFont Font, SKColor Color) Look(ColumnStyle style, PdfAccent accent) => style switch
    {
        ColumnStyle.Strong => (Main with { Weight = PdfWeight.SemiBold }, PdfStyle.Ink),
        ColumnStyle.Muted => (Main, PdfStyle.Muted),
        ColumnStyle.Number => (Main with { Weight = PdfWeight.Bold }, accent.Text),
        _ => (Main, PdfStyle.Ink),
    };

    private static void DrawTag(SKCanvas canvas, string text, float x, float top)
    {
        var width = PdfText.Width(text, Tag) + 10f;
        using var border = PdfStyle.Stroke(PdfStyle.TagBorder, 0.75f);
        canvas.DrawRoundRect(SKRect.Create(x, top - 1f, width, 12.5f), 6.25f, 6.25f, border);
        PdfText.Draw(canvas, text, x + 5f, top + 1.2f, Tag, PdfStyle.Subtle);
    }
}

/// <summary>A break in a table: a tinted band with a cup, the time, the name and a note.</summary>
/// <param name="row">The break row (time, label, note).</param>
internal sealed class TableBreakBlock(ReportRow row) : PdfBlock
{
    private static readonly PdfFont Time = new(PdfWeight.Bold, 9.25f);
    private static readonly PdfFont Label = new(PdfWeight.SemiBold, 9.25f);
    private static readonly PdfFont Note = new(PdfWeight.Regular, 9.25f);

    /// <inheritdoc />
    public override float Height => 32f;

    /// <inheritdoc />
    public override bool IsTableRow => true;

    /// <inheritdoc />
    public override void Draw(PdfContext context, float top)
    {
        var canvas = context.Canvas;
        using (var soft = PdfStyle.Fill(context.Accent.Soft))
        {
            canvas.DrawRoundRect(SKRect.Create(PdfStyle.Margin, top + 4f, PdfStyle.ContentWidth, 24f), 6f, 6f, soft);
        }

        var x = PdfStyle.Margin + 10f;
        PdfIcons.Draw(canvas, PdfIcons.Break, x, top + 9.5f, 13f, context.Accent.Text);
        x += 21f;
        var cells = row.Cells;
        var right = PdfStyle.PageWidth - PdfStyle.Margin - 10f;
        if (cells.Count > 0 && cells[0].Length > 0)
        {
            x += PdfText.Draw(canvas, cells[0], x, top + 10f, Time, PdfStyle.Ink) + 9f;
        }

        if (cells.Count > 1 && cells[1].Length > 0)
        {
            x += PdfText.Draw(canvas, PdfText.Fit(cells[1], Label, right - x), x, top + 10f, Label, PdfStyle.Ink) + 9f;
        }

        if (cells.Count > 2 && cells[2].Length > 0 && right - x > 20)
        {
            PdfText.Draw(canvas, PdfText.Fit(cells[2], Note, right - x), x, top + 10f, Note, PdfStyle.Muted);
        }
    }
}

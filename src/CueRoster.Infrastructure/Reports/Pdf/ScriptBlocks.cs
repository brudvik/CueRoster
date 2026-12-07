using CueRoster.Application.Reports;
using SkiaSharp;

namespace CueRoster.Infrastructure.Reports.Pdf;

/// <summary>
/// One team in the speaker's script, made to be read under pressure: the
/// planned time large on the left, the team name large, the speaker's text in
/// a comfortable size, the music, and a box to tick when it is announced.
/// </summary>
internal sealed class ScriptEntryBlock : PdfBlock
{
    private static readonly PdfFont Time = new(PdfWeight.ExtraBold, 17f);
    private static readonly PdfFont Badge = new(PdfWeight.Bold, 8f);
    private static readonly PdfFont Title = new(PdfWeight.Bold, 14f);
    private static readonly PdfFont Detail = new(PdfWeight.Regular, 10f);
    private static readonly PdfFont Text = new(PdfWeight.Regular, 11.5f);
    private static readonly PdfFont Music = new(PdfWeight.Regular, 9f);
    private const float TimeColumn = 60f, Gap = 14f, Box = 13f, Padding = 11f;
    private const float TitleLine = 18f, DetailLine = 13f, TextLine = 16.5f, MusicLine = 12f;
    private static readonly float ContentLeft = PdfStyle.Margin + TimeColumn + Gap;
    private static readonly float ContentWidth = PdfStyle.ContentWidth - TimeColumn - Gap - Gap - Box;

    private readonly ScriptItem _item;
    private readonly bool _detailOwnLine;
    private readonly IReadOnlyList<string> _text;

    /// <summary>Measures a block.</summary>
    /// <param name="item">The team's lines.</param>
    public ScriptEntryBlock(ScriptItem item)
    {
        _item = item;
        _detailOwnLine = item.Detail is { Length: > 0 } detail
            && PdfText.Width(item.Title, Title) + 10f + PdfText.Width(detail, Detail) > ContentWidth;
        _text = string.IsNullOrWhiteSpace(item.Text) ? [] : PdfText.Wrap(item.Text, Text, ContentWidth, maxLines: 14);
        var content = TitleLine + (_detailOwnLine ? DetailLine : 0)
            + (_text.Count > 0 ? 4f + (_text.Count * TextLine) : 0)
            + (string.IsNullOrEmpty(item.Music) ? 0 : 5f + MusicLine);
        Height = (2 * Padding) + Math.Max(content, 42f);
    }

    /// <summary>Gets the line naming this block, for the hint at the bottom of the page before.</summary>
    public string Summary => _item.Summary;

    /// <inheritdoc />
    public override float Height { get; }

    /// <inheritdoc />
    public override void Draw(PdfContext context, float top)
    {
        var canvas = context.Canvas;
        var y = top + Padding;
        PdfText.Draw(canvas, _item.Time, PdfStyle.Margin, y - 1f, Time, PdfStyle.Ink);
        if (_item.Badge is { Length: > 0 } badge)
        {
            var width = PdfText.Width(badge, Badge) + 12f;
            using var fill = PdfStyle.Fill(context.Accent.Text);
            canvas.DrawRoundRect(SKRect.Create(PdfStyle.Margin, y + 22f, width, 14f), 7f, 7f, fill);
            PdfText.Draw(canvas, badge, PdfStyle.Margin + 6f, y + 24.8f, Badge, SKColors.White);
        }

        var x = ContentLeft;
        var titleWidth = PdfText.Draw(canvas, PdfText.Fit(_item.Title, Title, ContentWidth), x, y, Title, PdfStyle.Ink);
        if (_item.Detail is { Length: > 0 } detail)
        {
            if (_detailOwnLine)
            {
                y += TitleLine;
                PdfText.Draw(canvas, PdfText.Fit(detail, Detail, ContentWidth), x, y, Detail, PdfStyle.Muted);
                y += DetailLine;
            }
            else
            {
                PdfText.Draw(canvas, detail, x + titleWidth + 10f, y + 3.3f, Detail, PdfStyle.Muted);
                y += TitleLine;
            }
        }
        else
        {
            y += TitleLine;
        }

        if (_text.Count > 0)
        {
            y += 4f;
            foreach (var line in _text)
            {
                PdfText.Draw(canvas, line, x, y, Text, PdfStyle.Ink);
                y += TextLine;
            }
        }

        if (_item.Music is { Length: > 0 } music)
        {
            y += 5f;
            PdfIcons.Draw(canvas, PdfIcons.Music, x, y, 10f, PdfStyle.Subtle);
            PdfText.Draw(canvas, PdfText.Fit(music, Music, ContentWidth - 16f), x + 16f, y + 0.5f, Music, PdfStyle.Subtle);
        }

        using (var box = PdfStyle.Stroke(PdfStyle.Ink, 1.4f))
        {
            canvas.DrawRoundRect(SKRect.Create(PdfStyle.PageWidth - PdfStyle.Margin - Box, top + Padding + 2f, Box, Box), 3f, 3f, box);
        }

        using var rule = PdfStyle.Stroke(PdfStyle.Line, 0.75f);
        canvas.DrawLine(PdfStyle.Margin, top + Height, PdfStyle.PageWidth - PdfStyle.Margin, top + Height, rule);
    }
}

/// <summary>A break in the speaker's script: a dashed band with the time, the name and what to say.</summary>
internal sealed class ScriptBreakBlock : PdfBlock
{
    private static readonly PdfFont Title = new(PdfWeight.ExtraBold, 12f);
    private static readonly PdfFont Note = new(PdfWeight.Regular, 10f);
    private const float Margin = 7f, Padding = 10f, NoteLine = 13.5f;
    private static readonly float TextLeft = PdfStyle.Margin + 13f + 15f + 11f;
    private static readonly float TextWidth = PdfStyle.PageWidth - PdfStyle.Margin - 13f - TextLeft;

    private readonly ScriptItem _item;
    private readonly IReadOnlyList<string> _note;

    /// <summary>Measures a break.</summary>
    /// <param name="item">The break.</param>
    public ScriptBreakBlock(ScriptItem item)
    {
        _item = item;
        _note = string.IsNullOrWhiteSpace(item.Text) ? [] : PdfText.Wrap(item.Text, Note, TextWidth, maxLines: 6);
        Height = (2 * Margin) + (2 * Padding) + 15f + (_note.Count * NoteLine);
    }

    /// <summary>Gets the line naming this block, for the hint at the bottom of the page before.</summary>
    public string Summary => _item.Summary;

    /// <inheritdoc />
    public override float Height { get; }

    /// <inheritdoc />
    public override void Draw(PdfContext context, float top)
    {
        var canvas = context.Canvas;
        var rect = SKRect.Create(PdfStyle.Margin, top + Margin, PdfStyle.ContentWidth, Height - (2 * Margin));
        using (var dashed = PdfStyle.Stroke(PdfStyle.Dash, 1.25f))
        {
            dashed.PathEffect = SKPathEffect.CreateDash([4f, 3f], 0);
            canvas.DrawRoundRect(rect, 8f, 8f, dashed);
        }

        var y = rect.Top + Padding;
        PdfIcons.Draw(canvas, PdfIcons.Break, PdfStyle.Margin + 13f, y, 15f, PdfStyle.Ink);
        var title = PdfStyle.Caps($"{_item.Time} · {_item.Title}");
        PdfText.Draw(canvas, PdfText.Fit(title, Title, TextWidth), TextLeft, y, Title, PdfStyle.Ink);
        y += 15f;
        foreach (var line in _note)
        {
            PdfText.Draw(canvas, line, TextLeft, y + 1f, Note, PdfStyle.Subtle);
            y += NoteLine;
        }
    }
}

/// <summary>
/// The line at the bottom of each page of a script: who comes first on the
/// next page, so turning the page never surprises the speaker, and what the
/// tick box means.
/// </summary>
internal static class ScriptPageHint
{
    /// <summary>The room the hint takes above the footer.</summary>
    public const float Height = 24f;

    private static readonly PdfFont Font = new(PdfWeight.Regular, 9f);
    private static readonly PdfFont Bold = new(PdfWeight.Bold, 9f);

    /// <summary>Draws the hint.</summary>
    /// <param name="canvas">The page.</param>
    /// <param name="script">The script, for its texts.</param>
    /// <param name="next">The summary of the first block on the next page, or <see langword="null"/> on the last page.</param>
    public static void Draw(SKCanvas canvas, ReportScript script, string? next)
    {
        var top = PdfStyle.BodyBottom - Height + 10f;
        var right = PdfStyle.PageWidth - PdfStyle.Margin;
        var legendWidth = PdfText.Width(script.AnnouncedLegend, Font);
        PdfText.Draw(canvas, script.AnnouncedLegend, right, top, Font, PdfStyle.Subtle, alignRight: true);
        using (var box = PdfStyle.Stroke(PdfStyle.Ink, 1.2f))
        {
            canvas.DrawRoundRect(SKRect.Create(right - legendWidth - 15f, top + 0.5f, 10f, 10f), 2.5f, 2.5f, box);
        }

        if (next is null)
        {
            return;
        }

        var parts = script.NextPageFormat.Split("{0}");
        var x = PdfStyle.Margin;
        var room = right - legendWidth - 30f - x;
        x += PdfText.Draw(canvas, parts[0], x, top, Font, PdfStyle.Subtle);
        x += PdfText.Draw(canvas, PdfText.Fit(next, Bold, room - (x - PdfStyle.Margin)), x, top, Bold, PdfStyle.Ink);
        if (parts.Length > 1 && parts[1].Length > 0)
        {
            PdfText.Draw(canvas, parts[1], x, top, Font, PdfStyle.Subtle);
        }
    }
}

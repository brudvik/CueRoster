using CueRoster.Application.Reports;
using SkiaSharp;

namespace CueRoster.Infrastructure.Reports.Pdf;

/// <summary>
/// Lays out a <see cref="Report"/> as an A4 PDF with SkiaSharp: the
/// organiser's logo and colour, figure tiles, a table or script that runs
/// over as many pages as needed, and a footer with page numbers.
/// </summary>
/// <remarks>
/// The report is first turned into blocks of known height, then split over
/// pages, and only then drawn, so every page can say "page 1 of 3". SkiaSharp
/// is MIT licensed and already comes with Avalonia; it embeds the font (only
/// the letters used) and the logo in the PDF.
/// </remarks>
internal static class PdfReportWriter
{
    // A logo is printed a few centimetres wide: more pixels than this only make the PDF larger.
    private const int MaxLogoPixels = 900;

    /// <summary>Writes the PDF.</summary>
    /// <param name="report">The report.</param>
    /// <param name="branding">The logo and colour.</param>
    /// <param name="output">Where to write it.</param>
    public static void Write(Report report, ReportBranding branding, Stream output)
    {
        using var logo = LoadLogo(branding.LogoPath) ?? LoadResource("CueRoster.Brand.logo.png");
        using var mark = LoadResource("CueRoster.Brand.mark.png");
        var chrome = new PdfChrome(report, logo, mark);
        var accent = new PdfAccent(branding.Accent);

        var (blocks, header) = Blocks(report);
        var script = report.Body as ReportScript;
        var hint = script is null ? 0 : ScriptPageHint.Height;
        var pages = PdfPaginator.Paginate(
            blocks,
            PdfStyle.BodyBottom - hint - chrome.FirstBodyTop,
            PdfStyle.BodyBottom - hint - PdfChrome.OtherBodyTop,
            header);

        var metadata = new SKDocumentPdfMetadata
        {
            Title = $"{report.Heading.Kicker} – {report.Heading.Title}",
            Creator = "CueRoster",
            Producer = "CueRoster",
            RasterDpi = 300,
        };
        using var document = SKDocument.CreatePdf(output, metadata);
        for (var i = 0; i < pages.Count; i++)
        {
            var canvas = document.BeginPage(PdfStyle.PageWidth, PdfStyle.PageHeight);
            var context = new PdfContext(canvas, accent);
            float top;
            if (i == 0)
            {
                chrome.DrawFirst(context);
                top = chrome.FirstBodyTop;
            }
            else
            {
                chrome.DrawOther(context);
                top = PdfChrome.OtherBodyTop;
            }

            for (var b = 0; b < pages[i].Count; b++)
            {
                var block = pages[i][b];
                top += b > 0 ? block.SpaceBefore : 0;
                block.Draw(context, top);
                top += block.Height;
            }

            if (script is not null)
            {
                ScriptPageHint.Draw(canvas, script, i + 1 < pages.Count ? FirstSummary(pages[i + 1]) : null);
            }

            chrome.DrawFooter(context, i + 1, pages.Count);
            document.EndPage();
        }

        document.Close();
    }

    /// <summary>Turns a report into blocks in reading order, with the table header if it has a table.</summary>
    /// <param name="report">The report.</param>
    /// <returns>The blocks and the table header.</returns>
    internal static (List<PdfBlock> Blocks, PdfBlock? Header) Blocks(Report report)
    {
        var blocks = new List<PdfBlock>();
        PdfBlock? header = null;
        switch (report.Body)
        {
            case ReportTable table:
                var layout = new TableLayout(table.Columns);
                header = new TableHeaderBlock(layout);
                blocks.AddRange(table.Rows.Select(row =>
                    row.Style == RowStyle.Break ? (PdfBlock)new TableBreakBlock(row) : new TableRowBlock(layout, row)));
                break;
            case ReportScript script:
                blocks.AddRange(script.Items.Select(item =>
                    item.IsBreak ? (PdfBlock)new ScriptBreakBlock(item) : new ScriptEntryBlock(item)));
                break;
        }

        if (report.Legend is { Length: > 0 } legend)
        {
            blocks.Add(new LegendBlock(legend));
        }

        if (report.Notice is { Length: > 0 } notice)
        {
            blocks.Add(new NoticeBlock(notice));
        }

        if (report.Signatures.Count > 0)
        {
            blocks.Add(new SignatureBlock(report.Signatures));
        }

        return (blocks, header);
    }

    private static string? FirstSummary(List<PdfBlock> page) =>
        page.Select(block => block switch
        {
            ScriptEntryBlock entry => entry.Summary,
            ScriptBreakBlock pause => pause.Summary,
            _ => null,
        }).FirstOrDefault(summary => summary is not null);

    /// <summary>
    /// Reads the organiser's logo, made smaller when it has far more pixels
    /// than print needs. A logo that has gone missing or cannot be read is
    /// left out (CueRoster's is printed): a report must never fail for it.
    /// </summary>
    private static SKImage? LoadLogo(string? path)
    {
        if (path is null || !File.Exists(path))
        {
            return null;
        }

        try
        {
            // Checked here too, from the header: the writer must be safe even if a caller forgot.
            using var codec = LogoReader.Open(path);
            using var bitmap = codec is null ? null : SKBitmap.Decode(codec);
            if (bitmap is null || bitmap.Width == 0 || bitmap.Height == 0)
            {
                return null;
            }

            var scale = Math.Min(1.0, (double)MaxLogoPixels / Math.Max(bitmap.Width, bitmap.Height));
            if (scale >= 1.0)
            {
                return SKImage.FromBitmap(bitmap);
            }

            var info = new SKImageInfo(Math.Max(1, (int)(bitmap.Width * scale)), Math.Max(1, (int)(bitmap.Height * scale)));
            using var smaller = bitmap.Resize(info, new SKSamplingOptions(SKCubicResampler.Mitchell));
            return smaller is null ? SKImage.FromBitmap(bitmap) : SKImage.FromBitmap(smaller);
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static SKImage? LoadResource(string name)
    {
        using var stream = typeof(PdfReportWriter).Assembly.GetManifestResourceStream(name);
        return stream is null ? null : SKImage.FromEncodedData(stream);
    }
}

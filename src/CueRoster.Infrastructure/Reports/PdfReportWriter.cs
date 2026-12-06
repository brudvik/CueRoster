using System.Globalization;
using System.Text;
using CueRoster.Application.Reports;

namespace CueRoster.Infrastructure.Reports;

/// <summary>
/// Lays out a <see cref="Report"/> as an A4 PDF: a title, a table that runs
/// over as many pages as needed with its header repeated, and a footer with
/// page numbers.
/// </summary>
/// <remarks>
/// Written by hand rather than with a library: a text-only table needs a
/// small part of PDF, and the built-in Helvetica font (every reader has it)
/// with Windows-1252 encoding covers Norwegian. Text is shortened to fit its
/// column (see <see cref="HelveticaMetrics"/>).
/// </remarks>
internal static class PdfReportWriter
{
    private const double PageWidth = 595.28, PageHeight = 841.89, Margin = 42;
    private const double BodySize = 9.5, HeaderSize = 9, TitleSize = 16, RowHeight = 15, Padding = 4;
    private const double NoteSize = 9, NoteLine = 12, NoteIndent = 18;
    private const int MaxNoteLines = 40;   // a page holds about fifty: a note never needs a page of its own
    private static readonly Encoding WinAnsi = new WinAnsiEncoding();

    /// <summary>Writes the PDF.</summary>
    /// <param name="report">The report.</param>
    /// <param name="output">Where to write it.</param>
    public static void Write(Report report, Stream output)
    {
        var pages = Paginate(report);
        var writer = new PdfObjects(output);
        writer.Header();

        // 1 catalog, 2 page tree, 3 regular font, 4 bold font, 5 information; then per page its page and content.
        var kids = string.Join(' ', pages.Select((_, i) => $"{6 + (2 * i)} 0 R"));
        writer.Object(1, "<< /Type /Catalog /Pages 2 0 R >>");
        writer.Object(2, $"<< /Type /Pages /Kids [{kids}] /Count {pages.Count} >>");
        writer.Object(3, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        writer.Object(4, "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
        writer.Object(5, $"<< /Title {Utf16(report.Title)} /Producer (CueRoster) >>");
        for (var i = 0; i < pages.Count; i++)
        {
            var content = Page(report, pages[i], i + 1, pages.Count);
            writer.Object(6 + (2 * i), string.Create(CultureInfo.InvariantCulture,
                $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 {PageWidth} {PageHeight}] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {7 + (2 * i)} 0 R >>"));
            writer.Stream(7 + (2 * i), content);
        }

        writer.Trailer(5 + (2 * pages.Count), infoObject: 5);
    }

    /// <summary>
    /// Splits the rows over pages by height (a row with a note takes more
    /// room); the first page has room taken by the title. A row and its note
    /// always stay on one page.
    /// </summary>
    private static List<List<(ReportRow Row, IReadOnlyList<string> Note)>> Paginate(Report report)
    {
        var usable = PageHeight - (2 * Margin) - 30;           // minus the footer
        var noteWidth = PageWidth - (2 * Margin) - (2 * Padding) - NoteIndent;
        var pages = new List<List<(ReportRow, IReadOnlyList<string>)>> { new() };
        var room = usable - 50 - RowHeight;                    // title, subtitle and table header
        foreach (var row in report.Rows)
        {
            IReadOnlyList<string> note = row.Note is { Length: > 0 } text
                ? [.. HelveticaMetrics.Wrap(text, NoteSize, noteWidth).Take(MaxNoteLines)]
                : [];
            var height = RowHeight + (note.Count * NoteLine);
            if (height > room && pages[^1].Count > 0)
            {
                pages.Add([]);
                room = usable - RowHeight;
            }

            pages[^1].Add((row, note));
            room -= height;
        }

        return pages;
    }

    private static byte[] Page(Report report, List<(ReportRow Row, IReadOnlyList<string> Note)> rows, int number, int count)
    {
        var page = new StringBuilder();
        var y = PageHeight - Margin;
        if (number == 1)
        {
            y -= TitleSize;
            Text(page, "F2", TitleSize, Margin, y, HelveticaMetrics.Fit(report.Title, TitleSize, PageWidth - (2 * Margin), bold: true), 0);
            y -= 18;
            Text(page, "F1", 10, Margin, y, HelveticaMetrics.Fit(report.Subtitle, 10, PageWidth - (2 * Margin)), 0.35);
            y -= 22;
        }

        var widths = ColumnWidths(report);
        y -= RowHeight;
        Row(page, report.Columns, report.Columns.Select(c => c.Header).ToList(), widths, y, "F2", HeaderSize, 0.25);
        Line(page, y - 4, 0.6);
        foreach (var (row, note) in rows)
        {
            y -= RowHeight;
            var gray = row.Style == RowStyle.Muted ? 0.45 : 0;
            if (row.Style == RowStyle.Warning)
            {
                page.Append("0.7 0.1 0.1 rg\n");
            }

            Row(page, report.Columns, row.Cells, widths, y, "F1", BodySize, gray);
            page.Append("0 g\n");
            foreach (var text in note)
            {
                y -= NoteLine;
                Text(page, "F1", NoteSize, Margin + Padding + NoteIndent, y, text, 0.3);
            }

            Line(page, y - 4, 0.9);
        }

        var footer = string.Create(CultureInfo.InvariantCulture, $"{report.Footer}    {number} / {count}");
        Text(page, "F1", 8, Margin, Margin - 10, HelveticaMetrics.Fit(footer, 8, PageWidth - (2 * Margin)), 0.45);
        return WinAnsi.GetBytes(page.ToString());
    }

    private static double[] ColumnWidths(Report report)
    {
        var total = report.Columns.Sum(c => c.Weight);
        return [.. report.Columns.Select(c => (PageWidth - (2 * Margin)) * c.Weight / total)];
    }

    private static void Row(StringBuilder page, IReadOnlyList<ReportColumn> columns, IReadOnlyList<string> cells,
        double[] widths, double y, string font, double size, double gray)
    {
        var x = Margin;
        for (var i = 0; i < columns.Count; i++)
        {
            var bold = font == "F2";
            var text = HelveticaMetrics.Fit(i < cells.Count ? cells[i] : string.Empty, size, widths[i] - (2 * Padding), bold);
            var left = columns[i].Align == ColumnAlign.Right
                ? x + widths[i] - Padding - HelveticaMetrics.Width(text, size, bold)
                : x + Padding;
            Text(page, font, size, left, y, text, gray);
            x += widths[i];
        }
    }

    /// <summary>Draws a text; a <paramref name="gray"/> of 0 keeps the colour already set (warning rows).</summary>
    private static void Text(StringBuilder page, string font, double size, double x, double y, string text, double? gray)
    {
        if (gray is > 0)
        {
            page.Append(CultureInfo.InvariantCulture, $"{gray:0.##} g\n");
        }

        page.Append(CultureInfo.InvariantCulture, $"BT /{font} {size:0.##} Tf {x:0.##} {y:0.##} Td (");
        foreach (var c in text)
        {
            if (c is '(' or ')' or '\\')
            {
                page.Append('\\');
            }

            page.Append(c);
        }

        page.Append(") Tj ET\n");
        if (gray is > 0)
        {
            page.Append("0 g\n");
        }
    }

    private static void Line(StringBuilder page, double y, double gray) =>
        page.Append(CultureInfo.InvariantCulture,
            $"{gray:0.##} G 0.5 w {Margin:0.##} {y:0.##} m {PageWidth - Margin:0.##} {y:0.##} l S\n");

    /// <summary>A text string for the document information, in UTF-16 so any title works.</summary>
    private static string Utf16(string text) =>
        "<FEFF" + Convert.ToHexString(Encoding.BigEndianUnicode.GetBytes(text)) + ">";
}

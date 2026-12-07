using System.Text;
using CueRoster.Application.Reports;
using CueRoster.Infrastructure.Reports.Pdf;

namespace CueRoster.Infrastructure.Reports;

/// <summary><see cref="IReportWriter"/> for PDF (<see cref="PdfReportWriter"/>) and CSV.</summary>
public sealed class ReportWriter : IReportWriter
{
    /// <inheritdoc />
    public void Write(Report report, ReportBranding branding, ReportFormat format, string path)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(branding);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        // Write next to the target and rename, so a failed export never leaves half a file.
        var temp = path + ".tmp";
        try
        {
            using (var stream = File.Create(temp))
            {
                if (format == ReportFormat.Pdf)
                {
                    PdfReportWriter.Write(report, branding, stream);
                }
                else
                {
                    WriteCsv(report, stream);
                }
            }

            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    /// <summary>
    /// CSV the way Norwegian Excel opens it directly: UTF-8 with a byte order
    /// mark and semicolons. Cells that start like a formula are prefixed with
    /// an apostrophe, so a team name such as "=HYPERLINK(...)" can never run
    /// in someone's spreadsheet (CSV injection).
    /// </summary>
    private static void WriteCsv(Report report, Stream stream)
    {
        if (report.Body is not ReportTable table)
        {
            throw new InvalidOperationException("Only a table can be written as CSV.");
        }

        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        var headers = new List<string>();
        foreach (var column in table.Columns)
        {
            headers.Add(column.Header);
            if (column.DetailsHeader is { } details)
            {
                headers.Add(details);
            }
        }

        writer.WriteLine(string.Join(';', headers.Select(Cell)));
        foreach (var row in table.Rows)
        {
            // A break row has fewer cells than columns; it is padded only where a details column sits between them.
            var cells = new List<string>();
            for (var i = 0; i < row.Cells.Count; i++)
            {
                cells.Add(row.Cells[i]);
                if (i < table.Columns.Count && table.Columns[i].DetailsHeader is not null)
                {
                    cells.Add(row.Details is { } d && i < d.Count ? d[i] ?? string.Empty : string.Empty);
                }
            }

            if (row.Note is not null)
            {
                cells.Add(row.Note);
            }

            writer.WriteLine(string.Join(';', cells.Select(Cell)));
        }
    }

    private static string Cell(string text)
    {
        if (text.Length > 0 && text[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            text = "'" + text;
        }

        return text.IndexOfAny([';', '"', '\n', '\r']) >= 0 ? "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : text;
    }
}

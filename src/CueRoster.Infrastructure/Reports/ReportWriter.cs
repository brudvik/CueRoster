using System.Text;
using CueRoster.Application.Reports;

namespace CueRoster.Infrastructure.Reports;

/// <summary><see cref="IReportWriter"/> for PDF and CSV.</summary>
public sealed class ReportWriter : IReportWriter
{
    /// <inheritdoc />
    public void Write(Report report, ReportFormat format, string path)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        // Write next to the target and rename, so a failed export never leaves half a file.
        var temp = path + ".tmp";
        using (var stream = File.Create(temp))
        {
            if (format == ReportFormat.Pdf)
            {
                PdfReportWriter.Write(report, stream);
            }
            else
            {
                WriteCsv(report, stream);
            }
        }

        File.Move(temp, path, overwrite: true);
    }

    /// <summary>
    /// CSV the way Norwegian Excel opens it directly: UTF-8 with a byte order
    /// mark and semicolons. Cells that start like a formula are prefixed with
    /// an apostrophe, so a team name such as "=HYPERLINK(...)" can never run
    /// in someone's spreadsheet (CSV injection).
    /// </summary>
    private static void WriteCsv(Report report, Stream stream)
    {
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        writer.WriteLine(string.Join(';', report.Columns.Select(c => Cell(c.Header))));
        foreach (var row in report.Rows)
        {
            var cells = row.Note is null ? row.Cells : [.. row.Cells, row.Note];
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

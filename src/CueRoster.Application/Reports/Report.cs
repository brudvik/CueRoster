using CueRoster.Application.Messaging;

namespace CueRoster.Application.Reports;

/// <summary>How a column's text is aligned.</summary>
public enum ColumnAlign
{
    /// <summary>Left aligned (text).</summary>
    Left,

    /// <summary>Right aligned (numbers and times).</summary>
    Right,
}

/// <summary>How a row stands out.</summary>
public enum RowStyle
{
    /// <summary>An ordinary row.</summary>
    Normal,

    /// <summary>A quieter row, such as a break in the program.</summary>
    Muted,

    /// <summary>A row that needs attention, such as an entry over its maximum time.</summary>
    Warning,
}

/// <summary>A column of a report table.</summary>
/// <param name="Header">The translated header.</param>
/// <param name="Weight">Its share of the page width, relative to the other columns.</param>
/// <param name="Align">How its text is aligned.</param>
public sealed record ReportColumn(string Header, double Weight, ColumnAlign Align = ColumnAlign.Left);

/// <summary>A row of a report table.</summary>
/// <param name="Cells">The cell texts, one per column.</param>
/// <param name="Style">How the row stands out.</param>
/// <param name="Note">
/// Free text printed under the row across the whole width, wrapped over as
/// many lines as it needs (such as the speaker's text); in CSV a last cell.
/// </param>
public sealed record ReportRow(IReadOnlyList<string> Cells, RowStyle Style = RowStyle.Normal, string? Note = null);

/// <summary>
/// A printable table, already translated: a title, a few lines about it, the
/// columns and the rows. The desktop builds it (it knows the language); the
/// exporters only lay it out, so a PDF and a CSV always say the same.
/// </summary>
/// <param name="Title">The title, such as "Program – Hall A · Zone 1".</param>
/// <param name="Subtitle">A line under the title, such as the event and its date.</param>
/// <param name="Columns">The columns.</param>
/// <param name="Rows">The rows.</param>
/// <param name="Footer">Text at the bottom of every page, such as when it was printed.</param>
public sealed record Report(
    string Title, string Subtitle, IReadOnlyList<ReportColumn> Columns, IReadOnlyList<ReportRow> Rows, string Footer);

/// <summary>The file formats a report can be written in.</summary>
public enum ReportFormat
{
    /// <summary>PDF, for printing and sending.</summary>
    Pdf,

    /// <summary>CSV, for spreadsheets.</summary>
    Csv,
}

/// <summary>Writes reports to files.</summary>
public interface IReportWriter
{
    /// <summary>Writes the report.</summary>
    /// <param name="report">The report.</param>
    /// <param name="format">The format.</param>
    /// <param name="path">Where to write it.</param>
    void Write(Report report, ReportFormat format, string path);
}

/// <summary>Writes a report to a file (only reads the event).</summary>
/// <param name="Report">The report.</param>
/// <param name="Format">The format.</param>
/// <param name="Path">Where to write it.</param>
public sealed record ExportReport(Report Report, ReportFormat Format, string Path) : ICommand<Unit>;

/// <summary>Handles <see cref="ExportReport"/>.</summary>
/// <param name="writer">Writes the file.</param>
public sealed class ExportReportHandler(IReportWriter writer) : ICommandHandler<ExportReport, Unit>
{
    /// <inheritdoc />
    public async Task<Unit> HandleAsync(ExportReport command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        await Task.Run(() => writer.Write(command.Report, command.Format, command.Path), cancellationToken)
            .ConfigureAwait(false);
        return Unit.Value;
    }
}

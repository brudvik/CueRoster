using CueRoster.Application.Branding;
using CueRoster.Application.Messaging;
using CueRoster.Application.Persistence;
using CueRoster.Application.Session;

namespace CueRoster.Application.Reports;

/// <summary>The file formats a report can be written in.</summary>
public enum ReportFormat
{
    /// <summary>PDF, for printing and sending.</summary>
    Pdf,

    /// <summary>CSV, for spreadsheets (tables only).</summary>
    Csv,
}

/// <summary>How a report looks: the organiser's logo and colour.</summary>
/// <param name="LogoPath">The logo picture, or <see langword="null"/> to print CueRoster's own.</param>
/// <param name="Accent">The colour, <c>#RRGGBB</c>.</param>
public sealed record ReportBranding(string? LogoPath, string Accent);

/// <summary>Writes reports to files.</summary>
public interface IReportWriter
{
    /// <summary>Writes the report.</summary>
    /// <param name="report">The report.</param>
    /// <param name="branding">The logo and colour.</param>
    /// <param name="format">The format.</param>
    /// <param name="path">Where to write it.</param>
    void Write(Report report, ReportBranding branding, ReportFormat format, string path);
}

/// <summary>Writes a report to a file, with the open event's logo and colour (only reads the event).</summary>
/// <param name="Report">The report.</param>
/// <param name="Format">The format.</param>
/// <param name="Path">Where to write it.</param>
public sealed record ExportReport(Report Report, ReportFormat Format, string Path) : ICommand<Unit>;

/// <summary>Handles <see cref="ExportReport"/>.</summary>
/// <param name="writer">Writes the file.</param>
/// <param name="session">The open event, whose logo and colour are used.</param>
/// <param name="media">Finds the logo picture.</param>
/// <param name="reader">Checks the logo before it is printed.</param>
public sealed class ExportReportHandler(IReportWriter writer, IEventSession session, IMediaStore media, ILogoReader reader) : ICommandHandler<ExportReport, Unit>
{
    /// <inheritdoc />
    public async Task<Unit> HandleAsync(ExportReport command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        // Read the branding here, on the caller's thread; the writing runs in the background.
        var branding = session.Current is { } evt ? GetEventBrandingHandler.Of(evt, media, reader) : EventBranding.None;
        var look = new ReportBranding(branding.LogoPath, branding.Accent);
        await Task.Run(() => writer.Write(command.Report, look, command.Format, command.Path), cancellationToken)
            .ConfigureAwait(false);
        return Unit.Value;
    }
}

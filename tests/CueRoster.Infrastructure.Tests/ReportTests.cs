using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CueRoster.Application.Reports;
using CueRoster.Infrastructure.Reports;

namespace CueRoster.Infrastructure.Tests;

/// <summary>Programs and change logs written as PDF and CSV.</summary>
public sealed partial class ReportTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private static Report Sample(int rows) => new(
        "Program – Hall A · Sone 1",
        "Vårstevnet 2027 · lørdag 13. mars",
        [new("#", 0.5, ColumnAlign.Right), new("Lag", 3), new("Innslag", 3), new("Maks tid", 1, ColumnAlign.Right)],
        [.. Enumerable.Range(1, rows).Select(i => new ReportRow(
            [i.ToString(CultureInfo.InvariantCulture), "Fjordbyen Drill (Ålesund)", "Åpning", "2:30"],
            i % 10 == 0 ? RowStyle.Muted : RowStyle.Normal))],
        "Skrevet ut 13.03.2027 09:58 · CueRoster");

    [Fact]
    public void A_long_program_becomes_a_valid_pdf_over_several_pages()
    {
        var path = Path.Combine(_temp.Path, "program.pdf");

        new ReportWriter().Write(Sample(120), ReportFormat.Pdf, path);

        var bytes = File.ReadAllBytes(path);
        var text = Encoding.Latin1.GetString(bytes);
        Assert.StartsWith("%PDF-1.4", text, StringComparison.Ordinal);
        Assert.EndsWith("%%EOF\n", text, StringComparison.Ordinal);
        Assert.Contains("/Count 3", text, StringComparison.Ordinal);
        Assert.Contains(@"(Fjordbyen Drill \(Ålesund\)) Tj", text, StringComparison.Ordinal);  // Å as one WinAnsi byte

        // Every entry of the cross reference table points at its object.
        var startXref = int.Parse(StartXref().Match(text).Groups[1].Value, CultureInfo.InvariantCulture);
        var offsets = XrefEntry().Matches(text[startXref..]).Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).ToList();
        for (var i = 0; i < offsets.Count; i++)
        {
            Assert.StartsWith($"{i + 1} 0 obj", text[offsets[i]..], StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Csv_opens_in_Norwegian_Excel_and_never_runs_formulas()
    {
        var path = Path.Combine(_temp.Path, "logg.csv");
        var report = new Report("Logg", string.Empty, [new("Lag", 1), new("Detaljer", 1)],
            [new ReportRow(["=HYPERLINK(\"x\")", "a;b"])], string.Empty);

        new ReportWriter().Write(report, ReportFormat.Csv, path);

        var bytes = File.ReadAllBytes(path);
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        var lines = Encoding.UTF8.GetString(bytes[3..]).Split(Environment.NewLine);
        Assert.Equal("Lag;Detaljer", lines[0]);
        Assert.Equal("\"'=HYPERLINK(\"\"x\"\")\";\"a;b\"", lines[1]);
    }

    [Fact]
    public void Notes_are_wrapped_under_their_row_and_take_room_on_the_page()
    {
        var path = Path.Combine(_temp.Path, "speaker.pdf");
        var note = "Klubb: Fjordbyen\nTrener Kari Nordmann. " + string.Join(' ', Enumerable.Repeat("Velkommen på gulvet!", 12));
        var report = Sample(40) with { Rows = [.. Sample(40).Rows.Select(r => r with { Note = note })] };

        new ReportWriter().Write(report, ReportFormat.Pdf, path);

        var text = Encoding.Latin1.GetString(File.ReadAllBytes(path));
        Assert.Contains("(Klubb: Fjordbyen) Tj", text, StringComparison.Ordinal);
        Assert.DoesNotContain("/Count 1 ", text, StringComparison.Ordinal);   // 40 rows fit one page; with notes they do not
        Assert.All(HelveticaMetrics.Wrap(note, 9, 300), line => Assert.True(HelveticaMetrics.Width(line, 9) <= 300));
    }

    [Fact]
    public void Text_too_long_for_its_column_is_shortened_with_an_ellipsis()
    {
        var fitted = HelveticaMetrics.Fit(new string('W', 100), 10, 60);

        Assert.EndsWith("…", fitted, StringComparison.Ordinal);
        Assert.True(HelveticaMetrics.Width(fitted, 10) <= 60);
    }

    [GeneratedRegex(@"startxref\n(\d+)")]
    private static partial Regex StartXref();

    [GeneratedRegex(@"(\d{10}) 00000 n")]
    private static partial Regex XrefEntry();
}

using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CueRoster.Application.Reports;
using CueRoster.Domain.Branding;
using CueRoster.Infrastructure.Reports;
using CueRoster.Infrastructure.Reports.Pdf;

namespace CueRoster.Infrastructure.Tests;

/// <summary>Programs, scripts and change logs written as PDF and CSV.</summary>
public sealed partial class ReportTests : IDisposable
{
    private static readonly ReportBranding Plain = new(null, BrandColor.Default);
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    internal static Report Program(int rows) => new(
        new ReportHeading("Program · Gulv A", "Vårstevnet 2027", "Lørdag 13. mars 2027 · Hall A"),
        new ReportTable(
            [
                new("#", 0.5, ColumnAlign.Right, ColumnStyle.Number), new("Lag", 3, Style: ColumnStyle.Strong),
                new("Øvelse", 3), new("Klasse", 1.5, Style: ColumnStyle.Tag), new("Maks tid", 1, ColumnAlign.Right, MarksWarning: true),
            ],
            [.. Enumerable.Range(1, rows).Select(i => i % 10 == 0
                ? ReportRow.Break("10:41–11:00", "Pause")
                : new ReportRow(
                    [i.ToString(CultureInfo.InvariantCulture), "Fjordbyen Drill (Ålesund)", "Åpning", "Junior", "2:30"],
                    i % 7 == 0 ? RowStyle.Warning : RowStyle.Normal) { Details = [null, "Fjordbyen DK", null, null, null] })]),
        new ReportFooter("Laget med", "Skrevet ut 13.03.2027 09:58", "Side {0} av {1}"))
    {
        Stats = [new("Øvelser", rows.ToString(CultureInfo.InvariantCulture)), new("Start", "10:00")],
        Legend = "Musikken er lengre enn makstiden.",
    };

    [Fact]
    public void A_long_program_becomes_a_valid_pdf_over_several_pages()
    {
        var path = Path.Combine(_temp.Path, "program.pdf");

        new ReportWriter().Write(Program(120), Plain, ReportFormat.Pdf, path);

        var text = Encoding.Latin1.GetString(File.ReadAllBytes(path));
        Assert.StartsWith("%PDF-", text, StringComparison.Ordinal);
        Assert.Contains("%%EOF", text[^32..], StringComparison.Ordinal);
        Assert.True(PageCount(text) >= 3, $"Expected several pages, got {PageCount(text)}.");
        Assert.Contains("/FontFile2", text, StringComparison.Ordinal);    // the font is embedded, so every computer prints the same
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void The_speakers_script_turns_long_texts_into_more_pages()
    {
        var shortPath = Path.Combine(_temp.Path, "short.pdf");
        var longPath = Path.Combine(_temp.Path, "long.pdf");
        var text = string.Join(' ', Enumerable.Repeat("Velkommen på gulvet, dette er laget som vant i fjor!", 6));

        new ReportWriter().Write(Script(6, null), Plain, ReportFormat.Pdf, shortPath);
        new ReportWriter().Write(Script(6, text), Plain, ReportFormat.Pdf, longPath);

        Assert.Equal(1, PageCount(Encoding.Latin1.GetString(File.ReadAllBytes(shortPath))));
        Assert.True(PageCount(Encoding.Latin1.GetString(File.ReadAllBytes(longPath))) > 1);
    }

    [Fact]
    public void Csv_opens_in_Norwegian_Excel_and_never_runs_formulas()
    {
        var path = Path.Combine(_temp.Path, "logg.csv");
        var report = Program(1) with
        {
            Body = new ReportTable([new("Lag", 1), new("Detaljer", 1)], [new ReportRow(["=HYPERLINK(\"x\")", "a;b"])]),
        };

        new ReportWriter().Write(report, Plain, ReportFormat.Csv, path);

        var bytes = File.ReadAllBytes(path);
        Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
        var lines = Encoding.UTF8.GetString(bytes[3..]).Split(Environment.NewLine);
        Assert.Equal("Lag;Detaljer", lines[0]);
        Assert.Equal("\"'=HYPERLINK(\"\"x\"\")\";\"a;b\"", lines[1]);
    }

    [Fact]
    public void Csv_gives_second_lines_a_column_of_their_own_when_they_have_a_header()
    {
        var path = Path.Combine(_temp.Path, "tider.csv");
        var report = Program(1) with
        {
            Body = new ReportTable(
                [new("Lag", 1, DetailsHeader: "Innslag"), new("Tid", 1), new("Klubb", 1)],
                [new ReportRow(["Ørnene", "2:31", "IL Nord"]) { Details = ["Show", null, "skjult"] }, ReportRow.Break("11:00", "Pause")]),
        };

        new ReportWriter().Write(report, Plain, ReportFormat.Csv, path);

        var lines = File.ReadAllText(path).Split(Environment.NewLine);
        Assert.Equal("Lag;Innslag;Tid;Klubb", lines[0]);
        Assert.Equal("Ørnene;Show;2:31;IL Nord", lines[1]);
        Assert.Equal("11:00;;Pause;", lines[2]);
    }

    [Fact]
    public void A_very_long_word_wraps_quickly_and_whole()
    {
        var path = Path.Combine(_temp.Path, "link.pdf");
        var text = string.Concat(Enumerable.Repeat("https://example.org/very/long/link/", 57));
        var clock = System.Diagnostics.Stopwatch.StartNew();

        new ReportWriter().Write(Script(40, text), Plain, ReportFormat.Pdf, path);

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(10), $"Took {clock.Elapsed}.");
        Assert.True(new FileInfo(path).Length > 0);
    }

    [Fact]
    public void A_script_cannot_be_written_as_csv()
    {
        var path = Path.Combine(_temp.Path, "script.csv");

        Assert.Throws<InvalidOperationException>(() => new ReportWriter().Write(Script(2, null), Plain, ReportFormat.Csv, path));
        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Pages_repeat_the_table_header_and_never_split_a_block()
    {
        var header = new FakeBlock(20, isRow: false);
        var blocks = Enumerable.Range(0, 10).Select(_ => (PdfBlock)new FakeBlock(30, isRow: true)).Append(new FakeBlock(50, isRow: false)).ToList();

        var pages = PdfPaginator.Paginate(blocks, firstPage: 115, otherPages: 200, header);

        Assert.Equal(3, pages.Count);
        Assert.Equal([header, blocks[0], blocks[1], blocks[2]], pages[0]);   // 20 + 3 × 30 fits 115; a fourth row would not
        Assert.Same(header, pages[1][0]);
        Assert.All(pages, page => Assert.True(page.Sum(b => b.Height) <= 200));
        Assert.Same(blocks[^1], pages[^1][^1]);
    }

    [Fact]
    public void A_block_taller_than_a_page_gets_a_page_of_its_own()
    {
        var blocks = new List<PdfBlock> { new FakeBlock(10, false), new FakeBlock(500, false), new FakeBlock(10, false) };

        var pages = PdfPaginator.Paginate(blocks, 100, 100, tableHeader: null);

        Assert.Equal(3, pages.Count);
        Assert.Single(pages[1]);
    }

    [Fact]
    public void Text_too_long_for_its_room_is_shortened_or_wrapped()
    {
        var font = new PdfFont(PdfWeight.Regular, 10);

        var fitted = PdfText.Fit(new string('W', 100), font, 60);
        var lines = PdfText.Wrap("Trener Kari Nordmann ønsker velkommen. " + new string('x', 80), font, 120);

        Assert.EndsWith("…", fitted, StringComparison.Ordinal);
        Assert.True(PdfText.Width(fitted, font) <= 60);
        Assert.True(lines.Count > 2);
        Assert.All(lines, line => Assert.True(PdfText.Width(line, font) <= 120.5f, line));
    }

    [Fact]
    public void A_pale_colour_is_darkened_until_text_in_it_reads_on_paper()
    {
        var accent = new PdfAccent("#FFE600");

        Assert.True(PdfAccent.Contrast(accent.Text) >= 4.5);
        Assert.Equal(SkiaSharp.SKColor.Parse("#FFE600"), accent.Band);
    }

    private static Report Script(int teams, string? text) => Program(1) with
    {
        Body = new ReportScript(
            [.. Enumerable.Range(1, teams).Select(i => new ScriptItem("10:06", $"Lag {i}", $"Nr. {i} · Lag {i}")
            {
                Badge = $"Nr. {i}", Detail = "Junior · Fjordbyen DK", Text = text, Music = "Parade — 2:55",
            })],
            "Neste side: {0}",
            "= annonsert"),
        Stats = [],
        Legend = null,
    };

    private static int PageCount(string pdf) =>
        PageCountPattern().Matches(pdf).Select(m => int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).Max();

    // The page tree's /Count is the number of pages; with nested page trees the root holds the largest.
    [GeneratedRegex(@"/Count (\d+)")]
    private static partial Regex PageCountPattern();

    private sealed class FakeBlock(float height, bool isRow) : PdfBlock
    {
        public override float Height => height;

        public override bool IsTableRow => isRow;

        public override void Draw(PdfContext context, float top)
        {
        }
    }
}

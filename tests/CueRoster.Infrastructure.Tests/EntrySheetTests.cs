using System.IO.Compression;
using System.Text;
using CueRoster.Application.Import;
using CueRoster.Infrastructure.Import;

namespace CueRoster.Infrastructure.Tests;

/// <summary>Reading registration lists from CSV and Excel.</summary>
public sealed class EntrySheetTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Norwegian_Excel_csv_with_semicolons_and_Latin1_is_read()
    {
        var path = Path.Combine(_temp.Path, "påmelding.csv");
        var text = "Lag;Klubb;Innslag;Klasse;Maks tid;Musikkfil\r\n"
            + "Fjordbyen Drill;Fjordbyen;Åpning;Junior;2:30;åpning.mp3\r\n"
            + "\"Sjøstjerna; elite\";;\"Solo \"\"Nordlys\"\"\";;150;\r\n"
            + ";;Uten lag;;;\r\n"
            + "Bølgen;;Duo;;to minutter;\r\n";
        File.WriteAllBytes(path, Encoding.Latin1.GetBytes(text));

        var sheet = new EntrySheetReader().Read(path);

        Assert.Equal(2, sheet.Rows.Count);
        Assert.Equal(new EntryRow("Fjordbyen Drill", "Fjordbyen", "Åpning", "Junior", TimeSpan.FromSeconds(150), "åpning.mp3"), sheet.Rows[0]);
        Assert.Equal(("Sjøstjerna; elite", "Solo \"Nordlys\"", TimeSpan.FromSeconds(150)), (sheet.Rows[1].Team, sheet.Rows[1].Entry, sheet.Rows[1].MaxDuration!.Value));
        Assert.Equal([4, 5], sheet.Skipped.Select(s => s.Row));
    }

    [Fact]
    public void Start_number_and_floor_columns_are_read_when_present()
    {
        var path = Path.Combine(_temp.Path, "startliste.csv");
        File.WriteAllText(path, "Startnr;Lag;Innslag;Gulv\n2;Bølgen;Solo;Gulv 2\nx;Fjordbyen;Åpning;\n", Encoding.UTF8);

        var sheet = new EntrySheetReader().Read(path);

        Assert.Equal((2, "Gulv 2"), (sheet.Rows[0].Order!.Value, sheet.Rows[0].Zone));
        Assert.Equal(((int?)null, (string?)null), (sheet.Rows[1].Order, sheet.Rows[1].Zone));   // "x" is not a number: kept, without a place
    }

    [Fact]
    public void An_xlsx_sheet_with_shared_strings_and_a_time_cell_is_read()
    {
        var path = Path.Combine(_temp.Path, "påmelding.xlsx");
        WriteXlsx(path);

        var sheet = new EntrySheetReader().Read(path);

        var row = Assert.Single(sheet.Rows);
        Assert.Equal(("Fjordbyen Drill", "Åpning"), (row.Team, row.Entry));
        Assert.Equal(150, row.MaxDuration!.Value.TotalSeconds, 0.01);
    }

    [Fact]
    public void An_xlsx_sheet_keeps_row_numbers_and_ignores_far_away_cells()
    {
        // Excel leaves out empty rows; a crafted cell far to the right must not
        // make the reader allocate millions of empty cells.
        var path = Path.Combine(_temp.Path, "hull.xlsx");
        WriteXlsx(path, "<row r=\"6\"><c r=\"A6\" t=\"inlineStr\"><is><t>Uten innslag</t></is></c><c r=\"ZZZZZZZZ6\"><v>1</v></c></row>");

        var sheet = new EntrySheetReader().Read(path);

        Assert.Single(sheet.Rows);
        Assert.Equal(6, Assert.Single(sheet.Skipped).Row);
    }

    [Fact]
    public void A_sheet_without_team_and_entry_columns_is_refused()
    {
        var path = Path.Combine(_temp.Path, "feil.csv");
        File.WriteAllText(path, "Navn,Alder\nKari,12\n");

        Assert.Throws<EntrySheetException>(() => new EntrySheetReader().Read(path));
    }

    [Theory]
    [InlineData("2:30", 150)]
    [InlineData("02:30", 150)]
    [InlineData("0:02:30", 150)]
    [InlineData("150", 150)]
    [InlineData("0,001736111", 150)]
    [InlineData("0.104166667", 150)] // "2:30" typed in Excel, stored as 2 h 30 min
    public void Times_are_read_in_the_usual_forms(string text, int seconds) =>
        Assert.Equal(seconds, EntrySheetReader.ParseDuration(text)!.Value.TotalSeconds, 0);

    [Theory]
    [InlineData("2,5")]
    [InlineData("1:30:00")]
    [InlineData("0:00")]
    public void Times_that_cannot_be_a_maximum_time_are_refused(string text) =>
        Assert.Null(EntrySheetReader.ParseDuration(text));

    /// <summary>A minimal workbook: the parts Excel needs to open it, and no more.</summary>
    private static void WriteXlsx(string path, string extraRows = "")
    {
        const string main = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        const string rel = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        void Part(string name, string xml)
        {
            using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
            writer.Write(xml);
        }

        Part("xl/workbook.xml", $"<workbook xmlns=\"{main}\" xmlns:r=\"{rel}\"><sheets><sheet name=\"Påmelding\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
        Part("xl/_rels/workbook.xml.rels", "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"worksheet\" Target=\"worksheets/sheet1.xml\"/></Relationships>");
        Part("xl/sharedStrings.xml", $"<sst xmlns=\"{main}\"><si><t>Lag</t></si><si><t>Innslag</t></si><si><t>Maks tid</t></si><si><r><t>Fjordbyen </t></r><r><t>Drill</t></r></si><si><t>Åpning</t></si></sst>");
        Part("xl/worksheets/sheet1.xml", $"<worksheet xmlns=\"{main}\"><sheetData>"
            + "<row r=\"1\"><c r=\"A1\" t=\"s\"><v>0</v></c><c r=\"B1\" t=\"s\"><v>1</v></c><c r=\"D1\" t=\"s\"><v>2</v></c></row>"
            + "<row r=\"2\"><c r=\"A2\" t=\"s\"><v>3</v></c><c r=\"B2\" t=\"s\"><v>4</v></c><c r=\"D2\"><v>0.001736111</v></c></row>"
            + extraRows + "</sheetData></worksheet>");
    }
}

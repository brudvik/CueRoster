using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace CueRoster.Infrastructure.Import;

/// <summary>
/// Reads the first worksheet of an .xlsx file with only the .NET libraries:
/// an .xlsx file is a ZIP of XML parts (Office Open XML).
/// </summary>
/// <remarks>
/// A spreadsheet comes from outside, so it is read defensively: DTDs are
/// refused (no entity expansion), each part is limited in size (no ZIP
/// bombs), and only cell values are read; formulas and macros never run.
/// </remarks>
internal static class XlsxParser
{
    private const long MaxPartBytes = 64L * 1024 * 1024;

    // A registration list has a handful of columns; references further out
    // (up to Excel's "XFD") are ignored instead of allocating cells for them.
    private const int MaxColumns = 256;
    private const int MaxCellChars = 32_767; // Excel's own limit per cell
    private const string MainNs = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string RelNs = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";

    /// <summary>Reads all rows of the first sheet.</summary>
    /// <param name="stream">The .xlsx file.</param>
    /// <returns>The rows, each a list of cell texts (empty cells are "").</returns>
    public static List<List<string>> Parse(Stream stream)
    {
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        var shared = ReadSharedStrings(zip);
        var sheet = FirstSheetPath(zip);
        var rows = new List<List<string>>();

        using var reader = Open(zip, sheet) ?? throw new InvalidDataException("The workbook has no worksheet.");
        List<string>? row = null;
        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element || reader.NamespaceURI != MainNs)
            {
                continue;
            }

            if (reader.LocalName == "row")
            {
                // Excel leaves empty rows out; keep them so row numbers in
                // messages match what the user sees in the spreadsheet.
                var number = int.TryParse(reader.GetAttribute("r"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var r)
                    ? r : rows.Count + 1;
                if (number > EntrySheetReader.MaxRows + 1)
                {
                    break;
                }

                while (rows.Count < number - 1)
                {
                    rows.Add([]);
                }

                row = [];
                rows.Add(row);
            }
            else if (reader.LocalName == "c" && row is not null)
            {
                var column = ColumnIndex(reader.GetAttribute("r")) ?? row.Count;
                if (column >= MaxColumns)
                {
                    continue;
                }

                var type = reader.GetAttribute("t");
                var value = ReadCell(reader, type, shared);
                while (row.Count < column)
                {
                    row.Add(string.Empty);
                }

                row.Add(value);
            }
        }

        return rows;
    }

    private static string ReadCell(XmlReader reader, string? type, List<string> shared)
    {
        if (reader.IsEmptyElement)
        {
            return string.Empty;
        }

        var builder = new StringBuilder();
        using var cell = reader.ReadSubtree();
        while (cell.Read())
        {
            if (cell.NodeType == XmlNodeType.Element && cell.LocalName is "v" or "t")
            {
                Append(builder, cell.ReadElementContentAsString());
            }
        }

        var text = builder.ToString();

        return type == "s" && int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index)
            && index >= 0 && index < shared.Count
            ? shared[index]
            : text;
    }

    private static List<string> ReadSharedStrings(ZipArchive zip)
    {
        var strings = new List<string>();
        using var reader = Open(zip, "xl/sharedStrings.xml");
        if (reader is null)
        {
            return strings;
        }

        while (reader.Read())
        {
            if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "si")
            {
                // Rich text splits a string into runs: join every <t> in the
                // item, but not the phonetic guide (<rPh>) some Asian text has.
                var text = new StringBuilder();
                using var item = reader.ReadSubtree();
                var depthOfPhonetic = -1;
                while (item.Read())
                {
                    if (item.NodeType == XmlNodeType.Element && item.LocalName == "rPh" && !item.IsEmptyElement)
                    {
                        depthOfPhonetic = item.Depth;
                    }
                    else if (item.NodeType == XmlNodeType.EndElement && item.Depth == depthOfPhonetic)
                    {
                        depthOfPhonetic = -1;
                    }
                    else if (depthOfPhonetic < 0 && item.NodeType == XmlNodeType.Element && item.LocalName == "t")
                    {
                        Append(text, item.ReadElementContentAsString());
                    }
                }

                strings.Add(text.ToString());
            }
        }

        return strings;
    }

    // Joins text runs, stopping at Excel's cell limit so a crafted part cannot
    // build huge strings.
    private static void Append(StringBuilder builder, string run) =>
        builder.Append(run.AsSpan(0, Math.Min(run.Length, Math.Max(0, MaxCellChars - builder.Length))));

    /// <summary>Follows workbook.xml and its relationships to the first sheet's part.</summary>
    private static string FirstSheetPath(ZipArchive zip)
    {
        string? relationId = null;
        using (var workbook = Open(zip, "xl/workbook.xml") ?? throw new InvalidDataException("Not an .xlsx workbook."))
        {
            while (relationId is null && workbook.Read())
            {
                if (workbook.NodeType == XmlNodeType.Element && workbook.LocalName == "sheet")
                {
                    relationId = workbook.GetAttribute("id", RelNs);
                }
            }
        }

        using var rels = Open(zip, "xl/_rels/workbook.xml.rels");
        while (relationId is not null && rels is not null && rels.Read())
        {
            if (rels.NodeType == XmlNodeType.Element && rels.LocalName == "Relationship" && rels.GetAttribute("Id") == relationId)
            {
                var target = rels.GetAttribute("Target") ?? string.Empty;
                return target.StartsWith('/') ? target.TrimStart('/') : "xl/" + target;
            }
        }

        return "xl/worksheets/sheet1.xml";
    }

    private static XmlReader? Open(ZipArchive zip, string path)
    {
        var entry = zip.GetEntry(path);
        if (entry is null)
        {
            return null;
        }

        if (entry.Length > MaxPartBytes)
        {
            throw new InvalidDataException($"The part '{path}' is too large.");
        }

        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreWhitespace = true,
            CloseInput = true,
            MaxCharactersInDocument = MaxPartBytes,
        };
        return XmlReader.Create(entry.Open(), settings);
    }

    /// <summary>The zero-based column of a cell reference such as "C7".</summary>
    private static int? ColumnIndex(string? reference)
    {
        if (string.IsNullOrEmpty(reference))
        {
            return null;
        }

        var index = 0;
        foreach (var c in reference.TakeWhile(char.IsAsciiLetter))
        {
            // Stop growing past the limit, so long references cannot overflow.
            index = Math.Min((index * 26) + (char.ToUpperInvariant(c) - 'A' + 1), MaxColumns + 1);
        }

        return index > 0 ? index - 1 : null;
    }
}

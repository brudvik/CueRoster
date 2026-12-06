using System.Globalization;
using CueRoster.Application.Import;

namespace CueRoster.Infrastructure.Import;

/// <summary>
/// Reads a registration list (.csv or .xlsx). The first row names the
/// columns, in English or Norwegian, in any order; see <see cref="Aliases"/>.
/// </summary>
public sealed class EntrySheetReader : IEntrySheetReader
{
    /// <summary>The most rows read; a registration list is far smaller.</summary>
    public const int MaxRows = 10_000;

    private const long MaxFileBytes = 32L * 1024 * 1024;

    // Header names per column, compared without case, spaces or punctuation.
    private static readonly Dictionary<string, string[]> Aliases = new()
    {
        ["team"] = ["team", "teamname", "lag", "lagnavn", "tropp"],
        ["club"] = ["club", "klubb", "forening", "korps"],
        ["entry"] = ["entry", "title", "innslag", "tittel", "program", "ovelse", "øvelse", "nummer"],
        ["category"] = ["category", "class", "kategori", "klasse", "divisjon"],
        ["max"] = ["maxtime", "max", "maxduration", "timelimit", "makstid", "maks", "tid", "maksimaltid"],
        ["music"] = ["music", "musicfile", "file", "song", "musikk", "musikkfil", "fil", "lydfil", "låt"],
        ["order"] = ["order", "runorder", "startorder", "startnumber", "startno", "startnr", "startnummer", "rekkefolge", "rekkefølge", "nr", "no"],
        ["zone"] = ["zone", "floor", "gulv", "sone", "bane", "arena"],
    };

    /// <inheritdoc />
    public EntrySheet Read(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        List<List<string>> table;
        try
        {
            if (new FileInfo(path).Length > MaxFileBytes)
            {
                throw new EntrySheetException("The file is too large for a registration list.");
            }

            table = Path.GetExtension(path).Equals(".xlsx", StringComparison.OrdinalIgnoreCase)
                ? XlsxParser.Parse(File.OpenRead(path))
                : CsvParser.Parse(File.ReadAllBytes(path));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or System.Xml.XmlException or UnauthorizedAccessException)
        {
            throw new EntrySheetException($"The file could not be read: {ex.Message}", ex);
        }

        if (table.Count == 0)
        {
            throw new EntrySheetException("The file is empty.");
        }

        var columns = MapColumns(table[0]);
        if (!columns.ContainsKey("team") || !columns.ContainsKey("entry"))
        {
            throw new EntrySheetException("The first row must name at least a team column and an entry column.");
        }

        var rows = new List<EntryRow>();
        var skipped = new List<SkippedRow>();
        for (var i = 1; i < Math.Min(table.Count, MaxRows + 1); i++)
        {
            var cells = table[i];
            string? Cell(string key) =>
                columns.TryGetValue(key, out var c) && c < cells.Count && !string.IsNullOrWhiteSpace(cells[c]) ? cells[c].Trim() : null;

            if (cells.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            var team = Cell("team");
            var entry = Cell("entry");
            if (team is null || entry is null)
            {
                skipped.Add(new SkippedRow(i + 1, "Team or entry is empty."));
                continue;
            }

            TimeSpan? max = null;
            if (Cell("max") is { } maxText)
            {
                max = ParseDuration(maxText);
                if (max is null)
                {
                    skipped.Add(new SkippedRow(i + 1, $"The time '{maxText}' is not m:ss."));
                    continue;
                }
            }

            // A start number that is not a whole number is left out rather
            // than refusing the row: the entry matters more than its place.
            int? order = int.TryParse(Cell("order"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : null;
            rows.Add(new EntryRow(team, Cell("club"), entry, Cell("category"), max, Cell("music"), order, Cell("zone")));
        }

        return new EntrySheet(rows, skipped);
    }

    /// <summary>
    /// Reads a time as m:ss, h:mm:ss, a number of seconds, or (from .xlsx) a
    /// fraction of a day, which is how spreadsheets store times.
    /// </summary>
    /// <remarks>
    /// Excel reads "2:30" typed in a cell as 2 hours 30 minutes, so a time of
    /// an hour or more from a spreadsheet is taken as minutes and seconds. A
    /// maximum time outside 10 seconds to an hour is a mistake (such as "2,5"
    /// meant as minutes) and is refused rather than guessed.
    /// </remarks>
    /// <param name="text">The cell text.</param>
    /// <returns>The time, or <see langword="null"/> when it is not one.</returns>
    public static TimeSpan? ParseDuration(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var trimmed = text.Trim();
        string[] formats = [@"m\:ss", @"mm\:ss", @"h\:mm\:ss", @"hh\:mm\:ss"];
        TimeSpan? time = null;
        if (TimeSpan.TryParseExact(trimmed, formats, CultureInfo.InvariantCulture, out var parsed))
        {
            time = parsed;
        }
        else if (double.TryParse(trimmed.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
            && number > 0 && number < 86_400)
        {
            time = number < 1 ? TimeSpan.FromDays(number) : TimeSpan.FromSeconds(number);
            if (number < 1 && time >= TimeSpan.FromHours(1))
            {
                time /= 60; // typed as m:ss, stored by Excel as h:mm
            }
        }

        return time is { } value && value >= TimeSpan.FromSeconds(10) && value <= TimeSpan.FromHours(1)
            ? TimeSpan.FromSeconds(Math.Round(value.TotalSeconds))
            : null;
    }

    private static Dictionary<string, int> MapColumns(List<string> header)
    {
        var map = new Dictionary<string, int>();
        for (var i = 0; i < header.Count; i++)
        {
            var name = new string([.. header[i].ToLowerInvariant().Where(char.IsLetterOrDigit)]);
            foreach (var (key, names) in Aliases)
            {
                if (!map.ContainsKey(key) && names.Contains(name))
                {
                    map[key] = i;
                }
            }
        }

        return map;
    }
}

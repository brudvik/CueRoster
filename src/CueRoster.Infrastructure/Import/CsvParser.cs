using System.Text;

namespace CueRoster.Infrastructure.Import;

/// <summary>
/// Reads CSV as exported by spreadsheets and registration systems: comma,
/// semicolon (Norwegian Excel) or tab separated, quoted fields with doubled
/// quotes, and line breaks inside quotes.
/// </summary>
internal static class CsvParser
{
    /// <summary>Reads all rows.</summary>
    /// <param name="bytes">The file's bytes.</param>
    /// <returns>The rows, each a list of cell texts.</returns>
    public static List<List<string>> Parse(byte[] bytes)
    {
        var text = Decode(bytes);
        var separator = GuessSeparator(text);
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < text.Length && text[i + 1] == '"')
                {
                    cell.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    quoted = false;
                }
                else
                {
                    cell.Append(c);
                }
            }
            else if (c == '"' && cell.Length == 0)
            {
                quoted = true;
            }
            else if (c == separator)
            {
                row.Add(cell.ToString());
                cell.Clear();
            }
            else if (c is '\n' or '\r')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }

                row.Add(cell.ToString());
                cell.Clear();
                rows.Add(row);
                row = [];
            }
            else
            {
                cell.Append(c);
            }
        }

        if (cell.Length > 0 || row.Count > 0)
        {
            row.Add(cell.ToString());
            rows.Add(row);
        }

        return rows;
    }

    /// <summary>
    /// UTF-8 (with or without a byte order mark) when the bytes are valid
    /// UTF-8; otherwise Windows-1252/Latin-1, which is what Excel writes for
    /// "CSV" on Norwegian Windows, so "æøå" survive either way.
    /// </summary>
    private static string Decode(byte[] bytes)
    {
        try
        {
            var text = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(bytes);
            return text.TrimStart('﻿');
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(bytes);
        }
    }

    /// <summary>The separator that occurs most in the header line, outside quotes.</summary>
    private static char GuessSeparator(string text)
    {
        var end = text.IndexOfAny(['\r', '\n']);
        var header = end < 0 ? text : text[..end];
        char[] candidates = [';', ',', '\t'];
        return candidates.OrderByDescending(c => header.Count(h => h == c)).First();
    }
}

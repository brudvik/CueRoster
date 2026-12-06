using System.Globalization;
using System.Text.Json;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

/// <summary>
/// Turns a change's stored values (JSON) into a short line people can read,
/// such as "Fanfare · fanfare.mp3 · 0:08": names, titles and lengths are kept;
/// identifiers are shown as the name of the zone, team, entry or track they
/// refer to (when it still exists), and file hashes are left out.
/// </summary>
public static class ChangeLogDetails
{
    /// <summary>Summarises <paramref name="json"/>; text that is not JSON is returned as it is.</summary>
    /// <param name="json">The change's values.</param>
    /// <param name="names">Names by identifier: zones, teams, entries and tracks.</param>
    /// <returns>The readable values, separated by " · ".</returns>
    public static string Summarize(string json, IReadOnlyDictionary<Guid, string> names)
    {
        ArgumentNullException.ThrowIfNull(names);
        if (string.IsNullOrWhiteSpace(json))
        {
            return string.Empty;
        }

        try
        {
            using var document = JsonDocument.Parse(json);
            var parts = new List<string>();
            Collect(document.RootElement, null, names, parts);
            return string.Join(" · ", parts.Distinct());
        }
        catch (JsonException)
        {
            return json;
        }
    }

    private static void Collect(JsonElement element, string? name, IReadOnlyDictionary<Guid, string> names, List<string> parts)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                // An identifier is stored as {"Value": "<guid>"}: shown by name, or left out.
                if (element.TryGetProperty("Value", out var value) && value.ValueKind == JsonValueKind.String
                    && Guid.TryParse(value.GetString(), out var id))
                {
                    if (names.TryGetValue(id, out var known))
                    {
                        parts.Add(known);
                    }

                    return;
                }

                foreach (var property in element.EnumerateObject())
                {
                    Collect(property.Value, property.Name, names, parts);
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    Collect(item, name, names, parts);
                }

                break;
            case JsonValueKind.String:
                var text = element.GetString();
                if (string.IsNullOrWhiteSpace(text) || name?.EndsWith("Hash", StringComparison.Ordinal) == true || Guid.TryParse(text, out _))
                {
                    return;
                }

                parts.Add(TimeSpan.TryParseExact(text, "c", CultureInfo.InvariantCulture, out var span) ? TimeText.Format(span) : text);
                break;
        }
    }
}

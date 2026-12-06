using System.Globalization;
using CueRoster.Domain;

namespace CueRoster.Application.Import;

/// <summary>A zone an import can put entries in.</summary>
/// <param name="Zone">The zone.</param>
/// <param name="Name">Its name, such as "Floor 2".</param>
public sealed record ImportZone(ZoneId Zone, string Name);

/// <summary>
/// Decides where and in which order imported entries go into the programs:
/// the floor a row names (by name, or by number as in "2" for "Floor 2"),
/// otherwise the zone given; and by start number when the list has them,
/// otherwise in the list's own order.
/// </summary>
public static class ImportPlanner
{
    /// <summary>Puts the rows in program order and picks each one's zone.</summary>
    /// <param name="rows">The rows, in the list's order.</param>
    /// <param name="zones">The event's zones.</param>
    /// <param name="fallback">The zone for rows that name none (or one that does not exist), or <see langword="null"/> to leave those out.</param>
    /// <returns>The row indexes in program order, each with its zone.</returns>
    public static IReadOnlyList<(int Row, ZoneId? Zone)> Plan(
        IReadOnlyList<EntryRow> rows, IReadOnlyList<ImportZone> zones, ZoneId? fallback)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(zones);

        // Rows with a start number first, by number; the rest after them in
        // list order. OrderBy is stable, so equal numbers keep the list order.
        return rows
            .Select((row, index) => (Row: index, Zone: FindZone(row.Zone, zones) ?? fallback, row.Order))
            .OrderBy(r => r.Order is null)
            .ThenBy(r => r.Order ?? 0)
            .Select(r => (r.Row, r.Zone))
            .ToList();
    }

    /// <summary>Finds the zone a row names.</summary>
    /// <param name="text">The row's floor, such as "Floor 2", "floor 2" or "2".</param>
    /// <param name="zones">The zones.</param>
    /// <returns>The zone, or <see langword="null"/> when none fits or more than one does.</returns>
    public static ZoneId? FindZone(string? text, IReadOnlyList<ImportZone> zones)
    {
        ArgumentNullException.ThrowIfNull(zones);
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var wanted = text.Trim();
        var byName = zones.Where(z => string.Equals(z.Name.Trim(), wanted, StringComparison.OrdinalIgnoreCase)).ToList();
        if (byName.Count == 1)
        {
            return byName[0].Zone;
        }

        // "2" is the zone whose name ends in the number 2 ("Floor 2", "Gulv 2").
        if (int.TryParse(wanted, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number))
        {
            var byNumber = zones.Where(z => TrailingNumber(z.Name) == number).ToList();
            return byNumber.Count == 1 ? byNumber[0].Zone : null;
        }

        return null;
    }

    private static int? TrailingNumber(string name)
    {
        var digits = new string([.. name.Trim().Reverse().TakeWhile(char.IsAsciiDigit).Reverse()]);
        return digits.Length > 0 && int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
    }
}

using System.Globalization;
using System.Text;

namespace CueRoster.Application.Import;

/// <summary>
/// Finds the music file for each row of a registration list among the files
/// of a folder: by the file name the list gives (with or without its
/// extension), or else by a file whose
/// name contains both the team and the entry (such as "Fjordbyen Drill -
/// Åpning.mp3").
/// </summary>
public static class MusicMatcher
{
    /// <summary>Matches rows to files.</summary>
    /// <param name="rows">The rows.</param>
    /// <param name="files">The full paths of the music files in the chosen folder.</param>
    /// <returns>The file per row, or <see langword="null"/> where none (or more than one) fits.</returns>
    public static IReadOnlyList<string?> Match(IReadOnlyList<EntryRow> rows, IReadOnlyList<string> files)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(files);
        var byName = files
            .GroupBy(f => Path.GetFileName(f), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var normalised = files.Select(f => (Path: f, Name: Normalise(Path.GetFileNameWithoutExtension(f)))).ToList();

        return rows.Select(row =>
        {
            // Only the name counts, so "..\..\secret.mp3" in a list cannot
            // reach outside the chosen folder.
            if (row.MusicFile is { } named)
            {
                // Lists often give the name without ".mp3": then any one file
                // with that name and a music extension fits.
                var name = Path.GetFileName(named);
                if (byName.TryGetValue(name, out var exact))
                {
                    return exact;
                }

                var stems = files.Where(f => string.Equals(Path.GetFileNameWithoutExtension(f), name, StringComparison.OrdinalIgnoreCase)).ToList();
                return stems.Count == 1 ? stems[0] : null;
            }

            var team = Normalise(row.Team);
            var entry = Normalise(row.Entry);
            var candidates = normalised.Where(f => f.Name.Contains(team, StringComparison.Ordinal)
                && f.Name.Contains(entry, StringComparison.Ordinal)).ToList();
            return candidates.Count == 1 ? candidates[0].Path : null;
        }).ToList();
    }

    /// <summary>Lower case, letters and digits only, accents removed but æ, ø and å kept.</summary>
    private static string Normalise(string text)
    {
        var builder = new StringBuilder();
        foreach (var c in text.ToLower(CultureInfo.InvariantCulture).Normalize(NormalizationForm.FormD))
        {
            if (char.IsLetterOrDigit(c))
            {
                builder.Append(c);
            }
        }

        // Decomposition splits "å" into "a" + ring; compose again so "å" stays "å".
        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}

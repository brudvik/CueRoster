using System.Text.Json;
using CueRoster.Application.Settings;

namespace CueRoster.Infrastructure.Settings;

/// <summary>
/// Keeps <see cref="RememberedNames"/> in <c>names.json</c> next to the
/// settings. A damaged file counts as empty: suggestions are a convenience
/// and must never stop the app.
/// </summary>
/// <param name="path">The file.</param>
public sealed class JsonNameMemoryStore(string path) : INameMemoryStore
{
    // A name longer than this is not a name; it keeps a tampered file from filling the suggestions.
    private const int MaxNameLength = 200;
    private const long MaxFileBytes = 4L * 1024 * 1024;
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };
    private readonly object _gate = new();

    /// <summary>Gets the file next to the settings file <paramref name="settingsPath"/>.</summary>
    /// <param name="settingsPath">The settings file.</param>
    /// <returns>The path of <c>names.json</c>.</returns>
    public static string NextTo(string settingsPath) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(settingsPath))!, "names.json");

    /// <inheritdoc />
    public RememberedNames Load()
    {
        lock (_gate)
        {
            try
            {
                var file = new FileInfo(path);
                if (!file.Exists || file.Length > MaxFileBytes)
                {
                    return RememberedNames.None;
                }

                var names = JsonSerializer.Deserialize<NamesFile>(File.ReadAllText(path), Json);
                return names is null
                    ? RememberedNames.None
                    : new RememberedNames(Clean(names.Teams), Clean(names.Clubs), Clean(names.Halls), Clean(names.Categories));
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                return RememberedNames.None;
            }
        }
    }

    /// <inheritdoc />
    public void Save(RememberedNames names)
    {
        ArgumentNullException.ThrowIfNull(names);
        lock (_gate)
        {
            var temp = path + ".tmp";
            if (names.IsEmpty)
            {
                // Forgetting removes the file, so nothing is left behind on a shared computer.
                // This one may fail loudly: the user asked for it and must know if it did not happen.
                File.Delete(temp);
                File.Delete(path);
                return;
            }

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
                File.WriteAllText(temp, JsonSerializer.Serialize(new NamesFile(names.Teams, names.Clubs, names.Halls, names.Categories), Json));
                File.Move(temp, path, overwrite: true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // Remembering is a convenience sent after a save or an open has
                // succeeded (a virus scanner or a sync tool may hold the file):
                // it must never turn that into an error. The names are simply
                // not remembered this time.
                TryDelete(temp);
            }
        }
    }

    private static void TryDelete(string file)
    {
        try
        {
            File.Delete(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Left for the next save, which overwrites it.
        }
    }

    private static IReadOnlyList<string> Clean(IReadOnlyList<string?>? names) =>
        RememberedNames.Merge((names ?? []).Where(n => n is null || n.Length <= MaxNameLength), []);

    /// <summary>The file's layout, kept apart from <see cref="RememberedNames"/> so the format is stable.</summary>
    private sealed record NamesFile(
        IReadOnlyList<string?>? Teams, IReadOnlyList<string?>? Clubs, IReadOnlyList<string?>? Halls, IReadOnlyList<string?>? Categories);
}

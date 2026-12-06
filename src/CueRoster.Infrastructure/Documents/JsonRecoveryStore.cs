using System.Text.Json;
using CueRoster.Application.Persistence;
using CueRoster.Domain;
using CueRoster.Domain.Snapshots;

namespace CueRoster.Infrastructure.Documents;

/// <summary>
/// Keeps recovery points as one JSON file per event in the local application
/// data. Only the event is written (not its music, which is in the media
/// store), so a recovery point is small and quick to write during a show.
/// </summary>
/// <param name="root">The folder for recovery files.</param>
public sealed class JsonRecoveryStore(string root) : IRecoveryStore
{
    private readonly object _gate = new();

    /// <summary>Gets the standard folder: LocalApplicationData/CueRoster/recovery.</summary>
    public static string DefaultRoot { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CueRoster", "recovery");

    /// <inheritdoc />
    public void Save(RecoveryPoint point)
    {
        ArgumentNullException.ThrowIfNull(point);
        var file = new RecoveryFile
        {
            FilePath = point.FilePath,
            SavedAt = point.SavedAt,
            Zone = point.Zone?.Value,
            ProgramItem = point.ProgramItem?.Value,
            Event = point.Event,
        };

        lock (_gate)
        {
            Directory.CreateDirectory(root);
            var path = PathOf(point.Event.Id);
            var temp = path + ".tmp";

            // Write then rename, so a crash while writing never leaves a half file.
            File.WriteAllBytes(temp, JsonSerializer.SerializeToUtf8Bytes(file, DocumentFormat.JsonOptions));
            File.Move(temp, path, overwrite: true);
        }
    }

    /// <inheritdoc />
    public IReadOnlyList<RecoveryPoint> LoadAll()
    {
        lock (_gate)
        {
            if (!Directory.Exists(root))
            {
                return [];
            }

            var points = new List<RecoveryPoint>();
            foreach (var path in Directory.EnumerateFiles(root, "*.json"))
            {
                try
                {
                    var file = JsonSerializer.Deserialize<RecoveryFile>(File.ReadAllBytes(path), DocumentFormat.JsonOptions);
                    if (file?.Event is { } snapshot)
                    {
                        points.Add(new RecoveryPoint(
                            snapshot,
                            file.FilePath,
                            file.SavedAt,
                            file.Zone is { } zone ? new ZoneId(zone) : null,
                            file.ProgramItem is { } item ? new ProgramItemId(item) : null));
                    }
                }
                catch (Exception ex) when (ex is JsonException or IOException)
                {
                    // A damaged recovery file cannot help; skip it rather than block the start.
                }
            }

            return [.. points.OrderByDescending(p => p.SavedAt)];
        }
    }

    /// <inheritdoc />
    public void Delete(EventId evt)
    {
        lock (_gate)
        {
            var path = PathOf(evt.Value);
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private string PathOf(Guid evt) => Path.Combine(root, $"{evt:N}.json");

    /// <summary>A recovery point as stored.</summary>
    internal sealed class RecoveryFile
    {
        public string? FilePath { get; set; }

        public DateTimeOffset SavedAt { get; set; }

        public Guid? Zone { get; set; }

        public Guid? ProgramItem { get; set; }

        public EventSnapshot? Event { get; set; }
    }
}

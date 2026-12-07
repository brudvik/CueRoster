using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using CueRoster.Application.Persistence;
using CueRoster.Domain;
using CueRoster.Domain.Snapshots;

namespace CueRoster.Infrastructure.Documents;

/// <summary>
/// Reads and writes <c>.cueroster</c> documents as ZIP archives; see
/// <see cref="DocumentFormat"/> for the layout.
/// </summary>
/// <param name="media">The local media store music is read from and extracted to.</param>
/// <param name="time">The clock used for the manifest's save time.</param>
public sealed class ZipEventDocumentStore(IMediaStore media, TimeProvider time) : IEventDocumentStore
{
    // Documents come from other computers, so their sizes are capped: the
    // JSON parts against running out of memory, music against filling the disk.
    private const long MaxJsonBytes = 32L * 1024 * 1024;
    private const long MaxMediaFileBytes = 1024L * 1024 * 1024;

    /// <inheritdoc />
    public async Task<SaveResult> SaveAsync(CompetitionEvent evt, string path, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(evt);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        // Read the event before the first await, on the caller's thread, so a
        // change made while the music is copied cannot tear the snapshot.
        var snapshot = evt.ToSnapshot();
        var hashes = evt.GetReferencedMedia().Order(StringComparer.Ordinal).ToList();

        var fullPath = Path.GetFullPath(path);
        var folder = Path.GetDirectoryName(fullPath)!;
        Directory.CreateDirectory(folder);

        // Write next to the target, then swap: the old document stays intact
        // until the new one is complete.
        var temp = Path.Combine(folder, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");
        var missing = new List<string>();
        try
        {
            var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await using (file.ConfigureAwait(false))
            {
                using var zip = new ZipArchive(file, ZipArchiveMode.Create);
                await WriteJsonAsync(zip, DocumentFormat.ManifestEntry, CreateManifest(), cancellationToken).ConfigureAwait(false);
                await WriteJsonAsync(zip, DocumentFormat.EventEntry, snapshot, cancellationToken).ConfigureAwait(false);

                foreach (var hash in hashes)
                {
                    if (media.FindPath(hash) is { } source)
                    {
                        // Music is already compressed; storing it as-is is faster and no larger.
                        var name = DocumentFormat.MediaFolder + Path.GetFileName(source);
                        await zip.CreateEntryFromFileAsync(source, name, CompressionLevel.NoCompression, cancellationToken)
                            .ConfigureAwait(false);
                    }
                    else if (hash != evt.Logo?.ContentHash)
                    {
                        // A missing logo is not missing music: reports print CueRoster's instead,
                        // and the logo dialog says so.
                        missing.Add(hash);
                    }
                }
            }

            var size = new FileInfo(temp).Length;
            File.Move(temp, fullPath, overwrite: true);
            return new SaveResult(fullPath, missing, size);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    /// <inheritdoc />
    public async Task<CompetitionEvent> OpenAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        try
        {
            var zip = await ZipFile.OpenReadAsync(path, cancellationToken).ConfigureAwait(false);
            await using (zip.ConfigureAwait(false))
            {
                var manifest = await ReadJsonAsync<DocumentManifest>(zip, DocumentFormat.ManifestEntry, cancellationToken)
                    .ConfigureAwait(false);
                if (manifest.Format != DocumentFormat.FormatName)
                {
                    throw new EventDocumentException("The file is not a CueRoster document.");
                }

                if (manifest.FormatVersion > DocumentFormat.CurrentVersion)
                {
                    throw new EventDocumentException(
                        $"The document was saved by a newer CueRoster ({manifest.Application}). Please update.");
                }

                var snapshot = await ReadJsonAsync<EventSnapshot>(zip, DocumentFormat.EventEntry, cancellationToken)
                    .ConfigureAwait(false);
                var evt = CompetitionEvent.FromSnapshot(snapshot);
                await ExtractMediaAsync(zip, evt.GetReferencedMedia(), cancellationToken).ConfigureAwait(false);
                return evt;
            }
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or DomainException)
        {
            throw new EventDocumentException("The file is damaged or not a CueRoster document.", ex);
        }
    }

    /// <summary>
    /// Copies music from the document into the local store. Files already
    /// stored are skipped. The hash is checked against the file name, so a
    /// damaged or tampered file is detected instead of played. Only music the
    /// event uses is extracted, so a document cannot fill the store with
    /// files nothing refers to.
    /// </summary>
    private async Task ExtractMediaAsync(ZipArchive zip, IEnumerable<string> referenced, CancellationToken cancellationToken)
    {
        var wanted = referenced.ToHashSet(StringComparer.Ordinal);
        foreach (var entry in zip.Entries.Where(entry => entry.FullName.StartsWith(DocumentFormat.MediaFolder, StringComparison.Ordinal)))
        {
            var expected = Path.GetFileNameWithoutExtension(entry.Name);
            if (!wanted.Remove(expected) || media.Contains(expected))
            {
                continue;
            }

            if (entry.Length > MaxMediaFileBytes)
            {
                throw new InvalidDataException($"Music file {entry.Name} is too large.");
            }

            var stream = new LimitedReadStream(await entry.OpenAsync(cancellationToken).ConfigureAwait(false), MaxMediaFileBytes);
            await using (stream.ConfigureAwait(false))
            {
                var actual = await media.AddAsync(stream, Path.GetExtension(entry.Name), cancellationToken).ConfigureAwait(false);
                if (!string.Equals(actual, expected, StringComparison.Ordinal))
                {
                    throw new EventDocumentException($"Music file {entry.Name} is damaged (content does not match its name).");
                }
            }
        }
    }

    private DocumentManifest CreateManifest()
    {
        var version = typeof(ZipEventDocumentStore).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0] ?? "?";
        return new DocumentManifest(
            DocumentFormat.FormatName, DocumentFormat.CurrentVersion, $"CueRoster {version}", time.GetLocalNow());
    }

    private static async Task WriteJsonAsync<T>(ZipArchive zip, string name, T value, CancellationToken cancellationToken)
    {
        var stream = await zip.CreateEntry(name, CompressionLevel.Optimal).OpenAsync(cancellationToken).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false))
        {
            await JsonSerializer.SerializeAsync(stream, value, DocumentFormat.JsonOptions, cancellationToken).ConfigureAwait(false);
        }
    }

    private static async Task<T> ReadJsonAsync<T>(ZipArchive zip, string name, CancellationToken cancellationToken)
    {
        var entry = zip.GetEntry(name) ?? throw new EventDocumentException($"The document has no {name}.");
        if (entry.Length > MaxJsonBytes)
        {
            throw new InvalidDataException($"{name} is too large.");
        }

        var stream = new LimitedReadStream(await entry.OpenAsync(cancellationToken).ConfigureAwait(false), MaxJsonBytes);
        await using (stream.ConfigureAwait(false))
        {
            return await JsonSerializer.DeserializeAsync<T>(stream, DocumentFormat.JsonOptions, cancellationToken)
                .ConfigureAwait(false) ?? throw new EventDocumentException($"{name} is empty.");
        }
    }
}

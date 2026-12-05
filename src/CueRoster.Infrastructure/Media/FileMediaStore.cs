using System.Globalization;
using System.Security.Cryptography;
using CueRoster.Application.Persistence;

namespace CueRoster.Infrastructure.Media;

/// <summary>
/// <see cref="IMediaStore"/> backed by a folder on this computer.
/// </summary>
/// <remarks>
/// <para>
/// Layout: <c>&lt;root&gt;/&lt;first two hash characters&gt;/&lt;hash&gt;&lt;extension&gt;</c>.
/// The two-character subfolders keep any single folder small, and the
/// extension is kept because audio decoders use it to pick a format.
/// </para>
/// <para>
/// A new file is first written to a temporary name while its hash is
/// computed, then moved into place. A crash mid-copy therefore never leaves
/// a file under a hash that does not match its content.
/// </para>
/// </remarks>
public sealed class FileMediaStore : IMediaStore
{
    private readonly string _root;

    /// <summary>Creates a store in <paramref name="root"/>, creating the folder if needed.</summary>
    /// <param name="root">The folder that holds the media files.</param>
    public FileMediaStore(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        _root = Path.GetFullPath(root);
        Directory.CreateDirectory(_root);
    }

    /// <summary>Gets the default folder: <c>CueRoster/media</c> under the user's local application data.</summary>
    public static string DefaultRoot =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CueRoster", "media");

    /// <inheritdoc />
    public bool Contains(string contentHash) => FindPath(contentHash) is not null;

    /// <inheritdoc />
    public string? FindPath(string contentHash)
    {
        if (!IsValidHash(contentHash))
        {
            return null;
        }

        var folder = FolderFor(contentHash);
        return Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, contentHash + "*").FirstOrDefault()
            : null;
    }

    /// <inheritdoc />
    public async Task<string> AddAsync(Stream content, string extension, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        var safeExtension = SanitizeExtension(extension);
        var temp = Path.Combine(_root, $".incoming-{Guid.NewGuid():N}{safeExtension}");

        try
        {
            string hash;
            var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
            await using (output.ConfigureAwait(false))
            {
                using var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                var buffer = new byte[81920];
                int read;
                while ((read = await content.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    hasher.AppendData(buffer, 0, read);
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                }

                hash = Convert.ToHexStringLower(hasher.GetHashAndReset());
            }

            // Same content already stored (perhaps under another extension): keep the existing file.
            if (!Contains(hash))
            {
                Directory.CreateDirectory(FolderFor(hash));
                File.Move(temp, Path.Combine(FolderFor(hash), hash + safeExtension));
            }

            return hash;
        }
        finally
        {
            File.Delete(temp);
        }
    }

    private string FolderFor(string hash) => Path.Combine(_root, hash[..2]);

    private static bool IsValidHash(string? hash) =>
        hash is { Length: 64 } && hash.All(c => char.IsAsciiHexDigitLower(c) || char.IsAsciiDigit(c));

    /// <summary>
    /// Keeps only a short, plain extension such as <c>.mp3</c>. Anything else
    /// (path characters, very long text) is dropped, so a crafted file name can
    /// never point outside the store.
    /// </summary>
    private static string SanitizeExtension(string? extension)
    {
        var trimmed = extension?.Trim().TrimStart('.') ?? string.Empty;
        return trimmed.Length is > 0 and <= 8 && trimmed.All(char.IsAsciiLetterOrDigit)
            ? "." + trimmed.ToLower(CultureInfo.InvariantCulture)
            : string.Empty;
    }
}

using System.Security.Cryptography;
using System.Text;
using CueRoster.Infrastructure.Media;

namespace CueRoster.Infrastructure.Tests;

/// <summary>The local media store: content addressing, deduplication and safety.</summary>
public sealed class FileMediaStoreTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task Adding_returns_the_SHA256_and_stores_the_file_under_it()
    {
        var store = new FileMediaStore(_temp.Combine("media"));
        var bytes = Encoding.UTF8.GetBytes("pretend this is music");

        var hash = await store.AddAsync(new MemoryStream(bytes), ".mp3", CancellationToken.None);

        Assert.Equal(Convert.ToHexStringLower(SHA256.HashData(bytes)), hash);
        var path = store.FindPath(hash);
        Assert.NotNull(path);
        Assert.EndsWith(hash + ".mp3", path, StringComparison.Ordinal);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(path));
    }

    [Fact]
    public async Task The_same_content_is_stored_once()
    {
        var store = new FileMediaStore(_temp.Combine("media"));
        var bytes = Encoding.UTF8.GetBytes("same song from two teams");

        var first = await store.AddAsync(new MemoryStream(bytes), ".mp3", CancellationToken.None);
        var second = await store.AddAsync(new MemoryStream(bytes), ".wav", CancellationToken.None);

        Assert.Equal(first, second);
        var files = Directory.GetFiles(_temp.Combine("media"), "*", SearchOption.AllDirectories);
        Assert.Single(files);
    }

    [Fact]
    public async Task Unsafe_extensions_are_dropped()
    {
        var store = new FileMediaStore(_temp.Combine("media"));

        var hash = await store.AddAsync(new MemoryStream([1, 2, 3]), "/../../evil", CancellationToken.None);

        var path = store.FindPath(hash)!;
        Assert.Equal(hash, Path.GetFileName(path));
        Assert.StartsWith(_temp.Combine("media"), path, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-hash")]
    [InlineData("../../../../etc/passwd")]
    public void Invalid_hashes_are_never_found(string hash)
    {
        var store = new FileMediaStore(_temp.Combine("media"));

        Assert.Null(store.FindPath(hash));
        Assert.False(store.Contains(hash));
    }

    [Fact]
    public async Task No_temporary_files_are_left_behind()
    {
        var store = new FileMediaStore(_temp.Combine("media"));

        await store.AddAsync(new MemoryStream([1, 2, 3]), ".mp3", CancellationToken.None);

        Assert.Empty(Directory.GetFiles(_temp.Combine("media"), ".incoming-*"));
    }
}

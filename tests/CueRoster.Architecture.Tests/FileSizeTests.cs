namespace CueRoster.Architecture.Tests;

/// <summary>
/// Enforces the project rule that no code file is longer than 300 lines.
/// A file that grows past the limit must be split (smaller types, partial
/// classes, separate handlers) before the build passes again.
/// </summary>
public sealed class FileSizeTests
{
    /// <summary>The maximum number of lines allowed in one code file.</summary>
    private const int MaxLines = 300;

    /// <summary>File types that count as code.</summary>
    private static readonly string[] CodeExtensions = [".cs", ".axaml", ".c", ".h"];

    /// <summary>Top-level folders that are scanned.</summary>
    private static readonly string[] ScannedFolders = ["src", "tests", "native"];

    /// <summary>Folders that hold generated output or third-party code (miniaudio), not code we write.</summary>
    private static readonly string[] IgnoredFolders = ["bin", "obj", "miniaudio"];

    [Fact]
    public void No_code_file_is_longer_than_300_lines()
    {
        var root = RepositoryRoot.Find();

        var tooLong = ScannedFolders
            .Select(folder => Path.Combine(root, folder))
            .Where(Directory.Exists)
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
            .Where(IsCodeFile)
            .Select(path => (Path: Path.GetRelativePath(root, path), Lines: File.ReadLines(path).Count()))
            .Where(file => file.Lines > MaxLines)
            .Select(file => $"{file.Path} ({file.Lines} lines)")
            .ToList();

        Assert.True(
            tooLong.Count == 0,
            $"These files exceed {MaxLines} lines and must be split:{Environment.NewLine}" +
            string.Join(Environment.NewLine, tooLong));
    }

    /// <summary>True for code files outside generated folders.</summary>
    private static bool IsCodeFile(string path)
    {
        var segments = path.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return CodeExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase)
            && !segments.Any(segment => IgnoredFolders.Contains(segment, StringComparer.OrdinalIgnoreCase));
    }
}

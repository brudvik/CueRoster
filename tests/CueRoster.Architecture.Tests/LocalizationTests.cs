using System.Xml.Linq;

namespace CueRoster.Architecture.Tests;

/// <summary>
/// Enforces that the application is complete in both languages: every English
/// resource file (<c>X.resx</c>) has a Norwegian twin (<c>X.nb.resx</c>) with
/// exactly the same keys, and no value is empty.
/// </summary>
public sealed class LocalizationTests
{
    public static TheoryData<string> EnglishResourceFiles()
    {
        var data = new TheoryData<string>();
        var root = RepositoryRoot.Find();
        foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.resx", SearchOption.AllDirectories)
                     .Where(path => Path.GetFileNameWithoutExtension(path).IndexOf('.', StringComparison.Ordinal) < 0))
        {
            data.Add(Path.GetRelativePath(root, file));
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(EnglishResourceFiles))]
    public void Norwegian_resources_have_the_same_keys_as_English(string englishFile)
    {
        var root = RepositoryRoot.Find();
        var english = Path.Combine(root, englishFile);
        var norwegian = Path.ChangeExtension(english, ".nb.resx");

        Assert.True(File.Exists(norwegian), $"Missing Norwegian resource file for {englishFile}.");

        var englishKeys = ReadEntries(english).Keys.Order(StringComparer.Ordinal).ToList();
        var norwegianKeys = ReadEntries(norwegian).Keys.Order(StringComparer.Ordinal).ToList();

        Assert.Equal(englishKeys, norwegianKeys);
    }

    [Theory]
    [MemberData(nameof(EnglishResourceFiles))]
    public void No_resource_value_is_empty(string englishFile)
    {
        var english = Path.Combine(RepositoryRoot.Find(), englishFile);
        var norwegian = Path.ChangeExtension(english, ".nb.resx");

        var empty = ReadEntries(english).Concat(ReadEntries(norwegian))
            .Where(entry => string.IsNullOrWhiteSpace(entry.Value))
            .Select(entry => entry.Key)
            .ToList();

        Assert.Empty(empty);
    }

    /// <summary>Reads the name/value pairs of a .resx file.</summary>
    private static Dictionary<string, string> ReadEntries(string path) =>
        XDocument.Load(path).Root!
            .Elements("data")
            .ToDictionary(
                data => (string)data.Attribute("name")!,
                data => (string?)data.Element("value") ?? string.Empty,
                StringComparer.Ordinal);
}

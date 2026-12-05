namespace CueRoster.Architecture.Tests;

/// <summary>Locates the repository root from inside the test output folder.</summary>
internal static class RepositoryRoot
{
    /// <summary>Walks up from the test output folder until it finds <c>CueRoster.slnx</c>.</summary>
    /// <returns>The full path of the repository root.</returns>
    /// <exception cref="InvalidOperationException">The solution file was not found.</exception>
    public static string Find()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CueRoster.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName
            ?? throw new InvalidOperationException("Could not find CueRoster.slnx above the test folder.");
    }
}

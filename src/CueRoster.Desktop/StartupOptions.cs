namespace CueRoster.Desktop;

/// <summary>Which colour mode the application uses.</summary>
public enum ThemeChoice
{
    /// <summary>Follow the operating system's light or dark setting.</summary>
    System,

    /// <summary>Always light.</summary>
    Light,

    /// <summary>Always dark.</summary>
    Dark,
}

/// <summary>
/// Options read from the command line at start-up.
/// </summary>
/// <remarks>
/// Mainly for development and testing, so both languages and both modes can be
/// checked without changing operating system settings:
/// <code>CueRoster --lang nb --theme dark</code>
/// A <c>.cueroster</c> path anywhere on the command line is opened at
/// start-up, which is what the operating system passes for "open with" or a
/// double-click. Unknown arguments are ignored.
/// </remarks>
/// <param name="Language">The UI culture name, or <see langword="null"/> to follow the operating system.</param>
/// <param name="Theme">The colour mode, or <see langword="null"/> when not given (then the saved setting applies).</param>
/// <param name="FilePath">An event file to open, or <see langword="null"/>.</param>
public sealed record StartupOptions(string? Language, ThemeChoice? Theme, string? FilePath = null)
{
    /// <summary>Parses <c>--lang &lt;en|nb&gt;</c> and <c>--theme &lt;system|light|dark&gt;</c>.</summary>
    /// <param name="args">The command-line arguments.</param>
    /// <returns>The options found; defaults for anything missing or invalid.</returns>
    public static StartupOptions Parse(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);

        string? language = null;
        ThemeChoice? theme = null;
        var file = args.FirstOrDefault(a => a.EndsWith(".cueroster", StringComparison.OrdinalIgnoreCase));

        for (var i = 0; i < args.Count - 1; i++)
        {
            var value = args[i + 1];
            switch (args[i].ToUpperInvariant())
            {
                case "--LANG":
                    language = value;
                    break;
                case "--THEME" when Enum.TryParse<ThemeChoice>(value, ignoreCase: true, out var parsed):
                    theme = parsed;
                    break;
            }
        }

        return new StartupOptions(language, theme, file);
    }
}

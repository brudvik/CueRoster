using System.Globalization;
using System.Resources;

namespace CueRoster.Desktop.Localization;

/// <summary>
/// Looks up UI text in the application's resource files.
/// </summary>
/// <remarks>
/// <para>
/// English lives in <c>Strings.resx</c> (the neutral fallback) and Norwegian
/// Bokmål in <c>Strings.nb.resx</c>. A culture such as <c>nb-NO</c> falls back
/// to <c>nb</c> and then to English, so a missing translation shows English
/// rather than nothing.
/// </para>
/// <para>
/// The culture is chosen once at start-up (from the command line or the
/// operating system). Switching language while running comes later, with
/// the Options dialog.
/// </para>
/// </remarks>
public static class Localizer
{
    private static readonly ResourceManager Resources =
        new("CueRoster.Desktop.Localization.Strings", typeof(Localizer).Assembly);

    /// <summary>The languages the application ships with, as culture names.</summary>
    public static IReadOnlyList<string> SupportedLanguages { get; } = ["en", "nb"];

    /// <summary>Gets the culture used for UI text.</summary>
    public static CultureInfo Culture { get; private set; } = CultureInfo.CurrentUICulture;

    /// <summary>
    /// Sets the UI language. Norwegian variants (<c>no</c>, <c>nn</c>, <c>nb-NO</c>)
    /// all map to Bokmål; anything unsupported falls back to English.
    /// </summary>
    /// <param name="cultureName">A culture name such as <c>en</c>, <c>nb</c> or <c>nb-NO</c>.</param>
    public static void SetLanguage(string cultureName)
    {
        ArgumentNullException.ThrowIfNull(cultureName);

        var language = cultureName.Split('-', '_')[0].ToUpperInvariant() switch
        {
            "NB" or "NO" or "NN" => "nb-NO",
            _ => "en",
        };

        Culture = CultureInfo.GetCultureInfo(language);
        CultureInfo.CurrentUICulture = Culture;
    }

    /// <summary>Gets how the UI's language writes numbers (the decimal separator), for number fields.</summary>
    public static NumberFormatInfo NumberFormat => Culture.NumberFormat;

    /// <summary>Gets the text for <paramref name="key"/> in the current language.</summary>
    /// <param name="key">The resource key, for example <c>Tab_Home</c>.</param>
    /// <returns>
    /// The translated text, or the key in square brackets when it is missing,
    /// so gaps are easy to spot in the UI.
    /// </returns>
    public static string Get(string key) =>
        Resources.GetString(key, Culture) ?? $"[{key}]";

    /// <summary>
    /// Gets a count with the right word form, such as "1 entry" or "3 entries",
    /// from the keys <c>{key}_One</c> and <c>{key}_Many</c>. Both English and
    /// Norwegian use the singular for exactly one.
    /// </summary>
    /// <param name="key">The key without suffix.</param>
    /// <param name="count">The number.</param>
    /// <returns>The formatted text.</returns>
    public static string Count(string key, int count) =>
        Format(count == 1 ? $"{key}_One" : $"{key}_Many", count);

    /// <summary>Gets translated text with placeholders such as <c>{0}</c> filled in.</summary>
    /// <param name="key">The resource key.</param>
    /// <param name="args">The values for the placeholders.</param>
    /// <returns>The formatted text, using the UI culture for numbers and dates.</returns>
    public static string Format(string key, params object?[] args) =>
        string.Format(Culture, Get(key), args);
}

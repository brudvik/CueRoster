using System.Globalization;
using System.Reflection;
using System.Runtime.InteropServices;
using CueRoster.Desktop.Localization;

namespace CueRoster.Desktop.ViewModels;

/// <summary>
/// The About dialog: what CueRoster is, its version, who made it, where the
/// source is and its licence, and a summary of this computer to paste into a
/// bug report.
/// </summary>
public sealed class AboutViewModel
{
    /// <summary>The author's name.</summary>
    public const string Author = "Kjell Arne Brudvik";

    /// <summary>The author's e-mail address, for questions and feedback.</summary>
    public const string Email = "kjell.arne@brudvik.org";

    /// <summary>The source code repository.</summary>
    public const string Repository = "https://github.com/brudvik/CueRoster";

    /// <summary>Creates the view model from this build's version.</summary>
    public AboutViewModel()
    {
        var full = typeof(AboutViewModel).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?";
        var plus = full.IndexOf('+', StringComparison.Ordinal);
        FullVersion = full;
        Version = plus < 0 ? full : full[..plus];

        // The SDK appends the full commit hash; seven characters are enough to find it.
        var commit = plus < 0 ? string.Empty : full[(plus + 1)..];
        Commit = commit.Length > 7 ? commit[..7] : commit;
    }

    /// <summary>Gets the version, such as <c>0.3.0</c>.</summary>
    public string Version { get; }

    /// <summary>Gets the short commit hash the build was made from, or an empty text.</summary>
    public string Commit { get; }

    /// <summary>Gets the version with the commit, such as "Version 0.3.0 (e8261aa)".</summary>
    public string VersionText => Commit.Length == 0
        ? Localizer.Format("About_Version", Version)
        : $"{Localizer.Format("About_Version", Version)} ({Commit})";

    /// <summary>Gets the author's name.</summary>
    public string AuthorName { get; } = Author;

    /// <summary>Gets the e-mail address.</summary>
    public string EmailAddress { get; } = Email;

    /// <summary>Gets the e-mail address as a link.</summary>
    public Uri EmailLink { get; } = new("mailto:" + Email);

    /// <summary>Gets the repository address without the scheme, for display.</summary>
    public string RepositoryText { get; } = Repository["https://".Length..];

    /// <summary>Gets the repository as a link.</summary>
    public Uri RepositoryLink { get; } = new(Repository);

    /// <summary>Gets the link to the licence.</summary>
    public Uri LicenceLink { get; } = new(Repository + "/blob/main/LICENSE");

    /// <summary>Gets the link to the third-party notices.</summary>
    public Uri NoticesLink { get; } = new(Repository + "/blob/main/THIRD-PARTY-NOTICES.md");

    /// <summary>Gets the full version, with the whole commit hash.</summary>
    public string FullVersion { get; }

    /// <summary>
    /// Gets a summary of this build and computer for a bug report: version,
    /// operating system, processor and .NET. No names, paths or event data.
    /// </summary>
    public string SystemInfo => string.Join(
        Environment.NewLine,
        $"CueRoster {FullVersion}",
        $"{RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})",
        RuntimeInformation.FrameworkDescription,
        $"{Localizer.Culture.Name} / {CultureInfo.CurrentCulture.Name}");
}

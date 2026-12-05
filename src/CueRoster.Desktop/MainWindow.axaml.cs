using System.Globalization;
using System.Reflection;
using System.Text;
using Avalonia.Controls;
using CueRoster.Desktop.Localization;

namespace CueRoster.Desktop;

/// <summary>
/// The main window: the Word-like shell around the ribbon, navigation pane,
/// run-order page and status bar. Layout lives in <c>MainWindow.axaml</c>.
/// </summary>
public sealed partial class MainWindow : Window
{
    /// <summary>Creates the window and fills in values that are not static text.</summary>
    public MainWindow()
    {
        InitializeComponent();
        VersionText.Text = string.Format(
            CultureInfo.CurrentCulture,
            CompositeFormat.Parse(Localizer.Get("Status_Version")),
            GetDisplayVersion());
    }

    /// <summary>
    /// Gets the version shown in the status bar, such as <c>0.1.0-alpha</c>,
    /// without the source-control hash the SDK appends after a <c>+</c>.
    /// </summary>
    private static string GetDisplayVersion()
    {
        var version = typeof(MainWindow).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "?";
        var plus = version.IndexOf('+', StringComparison.Ordinal);
        return plus < 0 ? version : version[..plus];
    }
}

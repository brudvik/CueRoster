using System.Globalization;
using Avalonia;
using CueRoster.Desktop.Localization;
using CueRoster.Infrastructure.Settings;

namespace CueRoster.Desktop;

/// <summary>
/// Process entry point. Sets the UI language and starts Avalonia.
/// </summary>
internal static class Program
{
    /// <summary>Starts the application.</summary>
    /// <remarks>
    /// Nothing that depends on Avalonia, third-party UI code or a
    /// SynchronizationContext may run before <c>StartWithClassicDesktopLifetime</c>:
    /// the framework is not initialised yet.
    /// </remarks>
    /// <param name="args">Command-line arguments; see <see cref="StartupOptions"/>.</param>
    [STAThread]
    public static void Main(string[] args)
    {
        // The language must be known before any window or XAML text is created.
        // Order: the command line, then this computer's saved choice, then the
        // operating system's language.
        var options = StartupOptions.Parse(args);
        var saved = new JsonMachineSettingsStore(JsonMachineSettingsStore.DefaultPath).Load();
        Localizer.SetLanguage(options.Language ?? saved.Language ?? CultureInfo.CurrentUICulture.Name);

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>Configures Avalonia. Also used by the XAML previewer, so keep it.</summary>
    /// <returns>The configured application builder.</returns>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
#if DEBUG
            .WithDeveloperTools()
#endif
            .WithInterFont()
            .LogToTrace();
}

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using CueRoster.Application;
using CueRoster.Audio;
using CueRoster.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace CueRoster.Desktop;

/// <summary>
/// The Avalonia application: applies start-up options, builds the dependency
/// injection container and opens the main window.
/// </summary>
public sealed partial class App : Avalonia.Application
{
    /// <summary>Gets the services available to the UI, built at start-up.</summary>
    public IServiceProvider Services { get; private set; } = null!;

    /// <inheritdoc />
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        Services = new ServiceCollection()
            .AddCueRosterApplication()
            .AddCueRosterInfrastructure()
            .AddCueRosterAudio()
            .BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            ApplyTheme(StartupOptions.Parse(desktop.Args ?? []).Theme);
            desktop.MainWindow = new MainWindow();
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// Sets light or dark mode. <see cref="ThemeVariant.Default"/> follows the
    /// operating system, which is what users get unless they choose otherwise.
    /// </summary>
    private void ApplyTheme(ThemeChoice choice) =>
        RequestedThemeVariant = choice switch
        {
            ThemeChoice.Light => ThemeVariant.Light,
            ThemeChoice.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };
}

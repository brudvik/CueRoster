using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using CueRoster.Application;
using CueRoster.Application.Messaging;
using CueRoster.Application.Playback;
using CueRoster.Application.Session;
using CueRoster.Audio;
using CueRoster.Desktop.Dialogs;
using CueRoster.Desktop.ViewModels;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace CueRoster.Desktop;

/// <summary>
/// The Avalonia application and composition root: builds the dependency
/// injection container, starts the playback timer and opens the main window.
/// </summary>
public sealed partial class App : Avalonia.Application
{
    private ServiceProvider? _services;

    /// <summary>Gets the services available to the UI, built at start-up.</summary>
    public IServiceProvider Services => _services ?? throw new InvalidOperationException("Not started.");

    /// <inheritdoc />
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        _services = new ServiceCollection()
            .AddCueRosterApplication()
            .AddCueRosterInfrastructure()
            .AddCueRosterAudio()
            .BuildServiceProvider();

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var options = StartupOptions.Parse(desktop.Args ?? []);
            ApplyTheme(options.Theme);

            var window = new MainWindow();
            var context = new UiContext(_services.GetRequiredService<IDispatcher>(), new WindowInteraction(window));
            var viewModel = new MainViewModel(context, _services.GetRequiredService<IEventSession>(), ApplyTheme);
            window.DataContext = viewModel;
            window.Opened += async (_, _) => await viewModel.InitializeAsync(options.FilePath).ConfigureAwait(true);
            desktop.MainWindow = window;

            // End points are checked on a timer thread, independent of the UI.
            _services.GetRequiredService<PlaybackTicker>().Start();
            desktop.Exit += (_, _) =>
            {
                viewModel.Dispose();
                _services.Dispose(); // stops the timer and releases the sound device
            };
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

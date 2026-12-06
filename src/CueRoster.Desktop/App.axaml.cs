using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using CueRoster.Application;
using CueRoster.Application.Messaging;
using CueRoster.Application.Display;
using CueRoster.Application.Playback;
using CueRoster.Application.Session;
using CueRoster.Application.Settings;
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
            var settings = _services.GetRequiredService<IMachineSettingsStore>().Load();
            ApplyTheme(options.Theme ?? SettingsViewModel.ToThemeChoice(settings.Theme));

            var window = new MainWindow();
            var context = new UiContext(_services.GetRequiredService<IDispatcher>(), new WindowInteraction(window));
            context.Mode.ShowAdvanced = settings.ShowAdvanced;
            var viewModel = new MainViewModel(
                context, _services.GetRequiredService<IEventSession>(), ApplyTheme, _services.GetRequiredService<IAudioDevices>(),
                _services.GetRequiredService<ILiveStatusChannel>());
            window.DataContext = viewModel;
            window.Opened += async (_, _) => await viewModel.InitializeAsync(options.FilePath).ConfigureAwait(true);
            desktop.MainWindow = window;

            // Closing the main window ends CueRoster, also with a hall screen still open on a projector:
            // otherwise the program would keep running with no way back to it.
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;

            // The saved sound output, by name; a missing one is shown as a warning.
            var player = _services.GetRequiredService<ShowPlayer>();
            player.NormalizeLoudness = settings.NormalizeLoudness;
            player.SetMixer(settings.Equalizer, settings.MasterVolume);
            PreviewHandler.Apply(_services.GetRequiredService<PreviewPlayer>(), settings, _services.GetRequiredService<IAudioDevices>());
            WarmUpHandler.Apply(_services.GetRequiredService<WarmUpPlayer>(), settings, _services.GetRequiredService<IAudioDevices>());
            player.SelectDevice(settings.AudioDevice);

            // End points are checked on a timer thread, independent of the UI.
            _services.GetRequiredService<PlaybackTicker>().Start();
            _services.GetRequiredService<ShowSignalRelay>();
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

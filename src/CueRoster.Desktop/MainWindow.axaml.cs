using System.Reflection;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels;

namespace CueRoster.Desktop;

/// <summary>
/// The main window. Layout lives in <c>MainWindow.axaml</c>; this file adds
/// the show keys (Space = GO, Escape = fade out, and with the setting on,
/// Page Down = GO and Page Up = back for a presenter clicker) and asks about
/// unsaved changes before closing.
/// </summary>
public sealed partial class MainWindow : Window
{
    private bool _closeConfirmed;

    /// <summary>Creates the window.</summary>
    public MainWindow()
    {
        InitializeComponent();
        VersionText.Text = Localizer.Format("Status_Version", GetDisplayVersion());

        // Tunnel: see the key before buttons and lists do, so Space is always
        // GO, even when a button has keyboard focus.
        AddHandler(KeyDownEvent, OnPreviewKeyDown, RoutingStrategies.Tunnel);
    }

    private MainViewModel? ViewModel => DataContext as MainViewModel;

    /// <inheritdoc />
    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnClosing(e);
        if (_closeConfirmed || ViewModel is null)
        {
            return;
        }

        // Closing cannot wait for a dialog, so cancel it, ask, and close
        // again if the user agrees.
        e.Cancel = true;
        if (await ViewModel.CanCloseAsync().ConfigureAwait(true))
        {
            await ViewModel.ForgetRecoveryAsync().ConfigureAwait(true);
            _closeConfirmed = true;
            Close();
        }
    }

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        // Typing in a text field (or a dialog) must never start the music.
        if (ViewModel is not { } vm || e.KeyModifiers != KeyModifiers.None || e.Source is TextBox)
        {
            return;
        }

        if (e.Key == Key.Escape && vm.IsBackstageOpen)
        {
            vm.IsBackstageOpen = false;
            e.Handled = true;
        }
        else if (e.Key == Key.Space && !vm.IsBackstageOpen)
        {
            vm.Playback.GoCommand.TryExecute();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            vm.Playback.FadeOutCommand.TryExecute();
            e.Handled = true;
        }
        else if (vm.Settings.PresenterKeys && !vm.IsBackstageOpen && e.Key is Key.PageDown or Key.PageUp)
        {
            // A presenter clicker's two buttons. Arrow keys are left alone:
            // they move through lists, and GO must never happen by accident.
            (e.Key == Key.PageDown ? vm.Playback.GoCommand : vm.Playback.BackCommand).TryExecute();
            e.Handled = true;
        }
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

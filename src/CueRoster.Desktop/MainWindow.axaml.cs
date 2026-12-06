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
    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);

        // "Restart into the new version" closes the window the normal way, so
        // unsaved changes are asked about first.
        if (ViewModel is { } vm)
        {
            vm.Updates.CloseRequested += (_, _) => Close();
        }
    }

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
            await ViewModel.Updates.OnClosingAsync().ConfigureAwait(true);
            _closeConfirmed = true;
            Close();
        }
    }

    private void OnPreviewKeyDown(object? sender, KeyEventArgs e)
    {
        if (ViewModel is { } main && e.Source is not TextBox && TryHandleOtherKeys(main, e))
        {
            e.Handled = true;
            return;
        }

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
            // Twice to fade out: a single Escape is often meant to close something.
            e.Handled = vm.Playback.PressEscape();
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
    /// F1 shows the keys; F5 switches between preparing and running the show
    /// (the key that starts a slide show); Ctrl+1 to Ctrl+9 play favorites.
    /// Favorites need Ctrl: a stray digit must never fade a team's music out
    /// for break music.
    /// </summary>
    private static bool TryHandleOtherKeys(MainViewModel vm, KeyEventArgs e)
    {
        if (e.Key == Key.F1 && e.KeyModifiers == KeyModifiers.None)
        {
            vm.ShowShortcutsCommand.TryExecute();
            return true;
        }

        if (e.Key == Key.F5 && e.KeyModifiers == KeyModifiers.None && vm.HasEvent)
        {
            (vm.Mode.IsShowMode ? vm.PrepareModeCommand : vm.ShowModeCommand).TryExecute();
            return true;
        }

        var number = e.Key is >= Key.D1 and <= Key.D9 ? e.Key - Key.D0
            : e.Key is >= Key.NumPad1 and <= Key.NumPad9 ? e.Key - Key.NumPad0 : 0;
        if (number > 0 && e.KeyModifiers == KeyModifiers.Control && !vm.IsBackstageOpen)
        {
            vm.Favorites.PlayNumber(number);
            return true;
        }

        return false;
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

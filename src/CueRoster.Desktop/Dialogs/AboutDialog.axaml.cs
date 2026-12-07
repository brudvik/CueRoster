using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using CueRoster.Desktop.ViewModels;

namespace CueRoster.Desktop.Dialogs;

/// <summary>The About dialog; see <see cref="AboutViewModel"/>.</summary>
public sealed partial class AboutDialog : Window
{
    /// <summary>Creates the dialog.</summary>
    public AboutDialog()
    {
        InitializeComponent();
        DataContext = new AboutViewModel();
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();

    // The clipboard belongs to the window, so copying is done here rather than in the view model.
    private async void OnCopyInfo(object? sender, RoutedEventArgs e)
    {
        if (DataContext is AboutViewModel about && Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(about.SystemInfo).ConfigureAwait(true);
            Copied.IsVisible = true;
        }
    }
}

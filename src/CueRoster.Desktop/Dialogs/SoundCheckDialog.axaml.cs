using Avalonia.Controls;
using Avalonia.Interactivity;
using CueRoster.Desktop.ViewModels;

namespace CueRoster.Desktop.Dialogs;

/// <summary>The sound check window. Layout is in <c>SoundCheckDialog.axaml</c>.</summary>
public sealed partial class SoundCheckDialog : Window
{
    /// <summary>Creates an empty dialog (needed by the XAML designer).</summary>
    public SoundCheckDialog() => InitializeComponent();

    /// <summary>Creates the dialog for a sound check.</summary>
    /// <param name="check">The sound check; stopped when the window closes.</param>
    public SoundCheckDialog(SoundCheckViewModel check)
        : this()
    {
        DataContext = check;
        Closed += (_, _) => check.Dispose();
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}

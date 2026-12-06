using Avalonia.Controls;
using Avalonia.Interactivity;
using CueRoster.Desktop.ViewModels;

namespace CueRoster.Desktop.Dialogs;

/// <summary>Shows the keyboard shortcuts. Layout is in <c>ShortcutsDialog.axaml</c>.</summary>
public sealed partial class ShortcutsDialog : Window
{
    /// <summary>Creates an empty dialog (needed by the XAML designer).</summary>
    public ShortcutsDialog() => InitializeComponent();

    /// <summary>Creates the dialog.</summary>
    /// <param name="lines">The shortcuts and headings.</param>
    public ShortcutsDialog(IReadOnlyList<ShortcutLine> lines)
        : this() => Lines.ItemsSource = lines;

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}

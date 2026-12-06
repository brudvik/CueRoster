using Avalonia.Controls;
using Avalonia.Input;
using CueRoster.Desktop.ViewModels;

namespace CueRoster.Desktop.Views;

/// <summary>
/// The check page. Layout and bindings are in <c>CheckPage.axaml</c>; this
/// file opens what a problem concerns when its line is double-clicked.
/// </summary>
public sealed partial class CheckPage : UserControl
{
    /// <summary>Creates the page.</summary>
    public CheckPage() => InitializeComponent();

    private void OnIssueDoubleTapped(object? sender, TappedEventArgs e) =>
        ((sender as ListBox)?.SelectedItem as CheckIssueViewModel)?.OpenCommand?.TryExecute();
}

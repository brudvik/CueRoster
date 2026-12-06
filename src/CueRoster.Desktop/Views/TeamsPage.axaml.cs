using Avalonia.Controls;
using Avalonia.Input;
using CueRoster.Desktop.ViewModels;

namespace CueRoster.Desktop.Views;

/// <summary>
/// Shows teams, entries and tracks. Layout and bindings are in
/// <c>TeamsPage.axaml</c>; this file only turns double-clicks into "edit".
/// </summary>
public sealed partial class TeamsPage : UserControl
{
    /// <summary>Creates the view.</summary>
    public TeamsPage() => InitializeComponent();

    private TeamsViewModel? ViewModel => DataContext as TeamsViewModel;

    private void OnTeamDoubleTapped(object? sender, TappedEventArgs e) => ViewModel?.EditTeamCommand?.TryExecute();

    private void OnEntryDoubleTapped(object? sender, TappedEventArgs e) => ViewModel?.EditEntryCommand?.TryExecute();

    private void OnTrackDoubleTapped(object? sender, TappedEventArgs e) => ViewModel?.EditTrackCommand?.TryExecute();
}

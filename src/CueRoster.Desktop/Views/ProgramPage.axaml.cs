using Avalonia.Controls;
using Avalonia.Input;
using CueRoster.Desktop.ViewModels;

namespace CueRoster.Desktop.Views;

/// <summary>
/// Shows a zone's program. Layout and bindings are in <c>ProgramPage.axaml</c>;
/// this file only turns double-clicks into commands.
/// </summary>
public sealed partial class ProgramPage : UserControl
{
    /// <summary>Creates the view.</summary>
    public ProgramPage() => InitializeComponent();

    private ProgramViewModel? ViewModel => DataContext as ProgramViewModel;

    /// <summary>Double-clicking a line makes it the next for GO.</summary>
    private void OnLineDoubleTapped(object? sender, TappedEventArgs e) => ViewModel?.CueCommand?.TryExecute();

    /// <summary>Double-clicking an unscheduled entry adds it to the program.</summary>
    private void OnUnscheduledDoubleTapped(object? sender, TappedEventArgs e) => ViewModel?.ScheduleCommand?.TryExecute();
}

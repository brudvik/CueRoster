using Avalonia.Controls;
using Avalonia.Interactivity;
using CueRoster.Desktop.ViewModels;

namespace CueRoster.Desktop.Dialogs;

/// <summary>The dialog for the event's logo and colour; see <see cref="EventLookViewModel"/>.</summary>
public sealed partial class EventLookDialog : Window
{
    /// <summary>Creates the dialog (for the designer).</summary>
    public EventLookDialog() => InitializeComponent();

    /// <summary>Creates the dialog for a view model.</summary>
    /// <param name="look">The view model.</param>
    public EventLookDialog(EventLookViewModel look)
        : this() => DataContext = look;

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}

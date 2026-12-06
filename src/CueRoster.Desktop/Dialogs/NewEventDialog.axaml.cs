using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.Dialogs;

/// <summary>
/// Asks for what a new event needs to begin with. Closes with a
/// <see cref="NewEventChoice"/>, or with <see langword="null"/> when cancelled.
/// </summary>
public sealed partial class NewEventDialog : Window
{
    /// <summary>Creates the dialog with the cursor in the name field.</summary>
    public NewEventDialog()
    {
        InitializeComponent();
        Title = Localizer.Get("Cmd_New");
        HallBox.Text = Localizer.Get("NewEvent_DefaultHall");
        Opened += (_, _) => Dispatcher.UIThread.Post(() => NameBox.Focus());
    }

    // A nameless event cannot be told apart in the recent list or a file name.
    private void OnNameChanged(object? sender, TextChangedEventArgs e) =>
        OkButton.IsEnabled = !string.IsNullOrWhiteSpace(NameBox.Text);

    private void OnOk(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            return;
        }

        var hall = string.IsNullOrWhiteSpace(HallBox.Text) ? Localizer.Get("NewEvent_DefaultHall") : HallBox.Text.Trim();
        var date = DatePicker.SelectedDate is { } day ? DateOnly.FromDateTime(day) : (DateOnly?)null;
        Close(new NewEventChoice(NameBox.Text.Trim(), date, hall, (int)(FloorsBox.Value ?? 1)));
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}

using Avalonia.Controls;
using Avalonia.Interactivity;

namespace CueRoster.Desktop.Dialogs;

/// <summary>Lets the user pick one option; closes with its index, or <see langword="null"/> when cancelled.</summary>
public sealed partial class ChoiceDialog : Window
{
    /// <summary>Creates an empty dialog (needed by the XAML designer).</summary>
    public ChoiceDialog()
        : this(string.Empty, string.Empty, [])
    {
    }

    /// <summary>Creates the dialog with the first option selected.</summary>
    /// <param name="title">The window title.</param>
    /// <param name="message">What to choose.</param>
    /// <param name="options">The options.</param>
    public ChoiceDialog(string title, string message, IReadOnlyList<string> options)
    {
        InitializeComponent();
        Title = title;
        MessageText.Text = message;
        OptionList.ItemsSource = options;
        OptionList.SelectedIndex = options.Count > 0 ? 0 : -1;
    }

    private void OnOk(object? sender, RoutedEventArgs e) =>
        Close(OptionList.SelectedIndex >= 0 ? OptionList.SelectedIndex : null);

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}

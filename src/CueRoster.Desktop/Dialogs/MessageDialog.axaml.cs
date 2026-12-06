using Avalonia.Controls;
using Avalonia.Interactivity;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.Dialogs;

/// <summary>Which buttons a <see cref="MessageDialog"/> shows.</summary>
public enum MessageButtons
{
    /// <summary>Only OK.</summary>
    Ok,

    /// <summary>Yes and No.</summary>
    YesNo,

    /// <summary>Yes, No and Cancel.</summary>
    YesNoCancel,
}

/// <summary>Shows a message or asks a question; closes with a <see cref="DialogChoice"/>.</summary>
public sealed partial class MessageDialog : Window
{
    /// <summary>Creates an empty dialog (needed by the XAML designer).</summary>
    public MessageDialog()
        : this(string.Empty, string.Empty, MessageButtons.Ok)
    {
    }

    /// <summary>Creates the dialog.</summary>
    /// <param name="title">The window title.</param>
    /// <param name="message">The message or question.</param>
    /// <param name="buttons">Which buttons to show.</param>
    public MessageDialog(string title, string message, MessageButtons buttons)
    {
        InitializeComponent();
        Title = title;
        MessageText.Text = message;

        // With only OK, the Yes button acts as OK and Escape still closes.
        if (buttons == MessageButtons.Ok)
        {
            YesButton.Content = Localizer.Get("Dialog_OK");
            NoButton.IsVisible = false;
            CancelButton.IsVisible = false;
            YesButton.IsCancel = true;
        }
        else if (buttons == MessageButtons.YesNo)
        {
            CancelButton.IsVisible = false;
            NoButton.IsCancel = true;
        }
    }

    private void OnYes(object? sender, RoutedEventArgs e) => Close(DialogChoice.Yes);

    private void OnNo(object? sender, RoutedEventArgs e) => Close(DialogChoice.No);

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(DialogChoice.Cancel);
}

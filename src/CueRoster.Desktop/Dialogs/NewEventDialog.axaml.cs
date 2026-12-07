using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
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
    private string? _template;

    /// <summary>Creates an empty dialog (needed by the XAML designer).</summary>
    public NewEventDialog()
        : this([])
    {
    }

    /// <summary>Creates the dialog with the cursor in the name field.</summary>
    /// <param name="halls">Hall names to offer as the user types.</param>
    public NewEventDialog(IReadOnlyList<string> halls)
    {
        InitializeComponent();
        Title = Localizer.Get("Cmd_New");
        HallBox.ItemsSource = halls;
        HallBox.Text = halls.Count > 0 ? halls[0] : Localizer.Get("NewEvent_DefaultHall");
        Opened += (_, _) => Dispatcher.UIThread.Post(() => NameBox.Focus());
    }

    // A nameless event cannot be told apart in the recent list or a file name.
    private void OnNameChanged(object? sender, TextChangedEventArgs e) =>
        OkButton.IsEnabled = !string.IsNullOrWhiteSpace(NameBox.Text);

    // The file picker belongs to this window, so it is opened here rather than through IUserInteraction.
    private async void OnChooseTemplate(object? sender, RoutedEventArgs e)
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Localizer.Get("NewEvent_TemplateChoose"),
            AllowMultiple = false,
            FileTypeFilter = [WindowInteraction.EventFileType()],
        }).ConfigureAwait(true);
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
        {
            ShowTemplate(path);
        }
    }

    private void OnClearTemplate(object? sender, RoutedEventArgs e) => ShowTemplate(null);

    private void ShowTemplate(string? path)
    {
        _template = path;
        var chosen = path is not null;
        TemplateText.Text = chosen ? Path.GetFileNameWithoutExtension(path) : Localizer.Get("NewEvent_TemplateNone");
        ToolTip.SetTip(TemplateText, path);
        ClearTemplateButton.IsVisible = chosen;
        KeepTeamsBox.IsVisible = chosen;
        TemplateHint.IsVisible = chosen;
        HallPanel.IsVisible = !chosen;
        FloorsPanel.IsVisible = !chosen;
    }

    private void OnOk(object? sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(NameBox.Text))
        {
            return;
        }

        var hall = string.IsNullOrWhiteSpace(HallBox.Text) ? Localizer.Get("NewEvent_DefaultHall") : HallBox.Text.Trim();
        var date = DatePicker.SelectedDate is { } day ? DateOnly.FromDateTime(day) : (DateOnly?)null;
        Close(new NewEventChoice(
            NameBox.Text.Trim(), date, hall, (int)(FloorsBox.Value ?? 1), _template, KeepTeamsBox.IsChecked == true));
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}

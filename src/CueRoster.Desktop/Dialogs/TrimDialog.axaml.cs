using Avalonia.Controls;
using Avalonia.Interactivity;
using CueRoster.Desktop.ViewModels;

namespace CueRoster.Desktop.Dialogs;

/// <summary>
/// The track editor window. Closes with <see langword="true"/> on OK; the
/// values are then read from the <see cref="TrimEditorViewModel"/>.
/// </summary>
public sealed partial class TrimDialog : Window
{
    /// <summary>Creates an empty dialog (needed by the XAML designer).</summary>
    public TrimDialog() => InitializeComponent();

    /// <summary>Creates the dialog for an editor.</summary>
    /// <param name="editor">The track being edited; disposed when the window closes.</param>
    public TrimDialog(TrimEditorViewModel editor)
        : this()
    {
        ArgumentNullException.ThrowIfNull(editor);
        DataContext = editor;
        Title = editor.Title;
        Opened += (_, _) => TitleBox.Focus();
        Closed += (_, _) => editor.Dispose();
    }

    private void OnOk(object? sender, RoutedEventArgs e) => Close(true);

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(false);
}

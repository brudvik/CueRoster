using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.Dialogs;

/// <summary>One editable field in <see cref="InputDialog"/>.</summary>
/// <param name="field">The field as the caller described it.</param>
public sealed class InputFieldEditor(InputField field)
{
    /// <summary>Gets the label.</summary>
    public string Label { get; } = field.Label;

    /// <summary>Gets the hint shown in the empty field.</summary>
    public string? Hint { get; } = field.Hint;

    /// <summary>Gets whether the field takes several lines.</summary>
    public bool Multiline { get; } = field.Multiline;

    /// <summary>Gets the values offered in a drop-down; any other text may still be typed.</summary>
    public IReadOnlyList<string> Suggestions { get; } = field.Suggestions ?? [];

    /// <summary>Gets whether the field is a drop-down with suggestions rather than a plain text box.</summary>
    public bool HasSuggestions => Suggestions.Count > 0;

    /// <summary>Gets the names offered as the user types.</summary>
    public IReadOnlyList<string> Completions { get; } = field.Completions ?? [];

    /// <summary>Gets whether the field completes names as the user types (and has no drop-down).</summary>
    public bool HasCompletions => Completions.Count > 0 && !HasSuggestions;

    /// <summary>Gets whether the field is a plain text box.</summary>
    public bool IsPlain => !HasSuggestions && !HasCompletions;

    /// <summary>Gets or sets the text typed.</summary>
    public string Value { get; set; } = field.Value;
}

/// <summary>
/// Asks for one or more text values. Closes with the values in field order,
/// or with <see langword="null"/> when cancelled.
/// </summary>
public sealed partial class InputDialog : Window
{
    private readonly IReadOnlyList<InputFieldEditor> _fields;

    /// <summary>Creates an empty dialog (needed by the XAML designer).</summary>
    public InputDialog()
        : this(string.Empty, [])
    {
    }

    /// <summary>Creates the dialog.</summary>
    /// <param name="title">The window title.</param>
    /// <param name="fields">The fields to show.</param>
    public InputDialog(string title, IReadOnlyList<InputField> fields)
    {
        InitializeComponent();
        Title = title;
        _fields = fields.Select(f => new InputFieldEditor(f)).ToList();
        FieldList.ItemsSource = _fields;

        // Put the cursor in the first field, with its text selected, so the
        // user can type straight away.
        Opened += (_, _) => Dispatcher.UIThread.Post(() =>
        {
            // A field shows either a text box or an editable drop-down (which
            // has a text box inside), so skip the hidden one.
            if (FieldList.GetVisualDescendants().OfType<TextBox>().FirstOrDefault(t => t.IsEffectivelyVisible) is { } first)
            {
                first.Focus();
                first.SelectAll();
            }
        });
    }

    private void OnOk(object? sender, RoutedEventArgs e) =>
        Close(_fields.Select(f => f.Value?.Trim() ?? string.Empty).ToList());

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}

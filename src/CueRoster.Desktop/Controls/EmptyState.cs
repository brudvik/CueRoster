using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace CueRoster.Desktop.Controls;

/// <summary>
/// What an empty list or page shows instead of white space: a large icon in a
/// soft circle, a heading that says what is missing, a line on how to fill
/// it, and optionally buttons that do it. The look comes from the
/// <c>emptyIcon</c>, <c>emptyTitle</c> and <c>emptyText</c> styles in
/// <c>Themes/AppStyles.axaml</c>, so every empty state looks the same.
/// </summary>
public sealed class EmptyState : UserControl
{
    /// <summary>Defines the <see cref="Icon"/> property.</summary>
    public static readonly StyledProperty<Geometry?> IconProperty = AvaloniaProperty.Register<EmptyState, Geometry?>(nameof(Icon));

    /// <summary>Defines the <see cref="Title"/> property.</summary>
    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<EmptyState, string?>(nameof(Title));

    /// <summary>Defines the <see cref="Text"/> property.</summary>
    public static readonly StyledProperty<string?> TextProperty = AvaloniaProperty.Register<EmptyState, string?>(nameof(Text));

    /// <summary>Defines the <see cref="ActionText"/> property.</summary>
    public static readonly StyledProperty<string?> ActionTextProperty = AvaloniaProperty.Register<EmptyState, string?>(nameof(ActionText));

    /// <summary>Defines the <see cref="ActionCommand"/> property.</summary>
    public static readonly StyledProperty<ICommand?> ActionCommandProperty = AvaloniaProperty.Register<EmptyState, ICommand?>(nameof(ActionCommand));

    /// <summary>Defines the <see cref="SecondActionText"/> property.</summary>
    public static readonly StyledProperty<string?> SecondActionTextProperty = AvaloniaProperty.Register<EmptyState, string?>(nameof(SecondActionText));

    /// <summary>Defines the <see cref="SecondActionCommand"/> property.</summary>
    public static readonly StyledProperty<ICommand?> SecondActionCommandProperty = AvaloniaProperty.Register<EmptyState, ICommand?>(nameof(SecondActionCommand));

    /// <summary>Defines the <see cref="IsCompact"/> property.</summary>
    public static readonly StyledProperty<bool> IsCompactProperty = AvaloniaProperty.Register<EmptyState, bool>(nameof(IsCompact));

    private readonly Border _circle = new();
    private readonly Avalonia.Controls.Shapes.Path _icon = new();
    private readonly TextBlock _title = new();
    private readonly TextBlock _text = new();
    private readonly Button _action = new();
    private readonly Button _second = new();

    /// <summary>Creates the empty state.</summary>
    public EmptyState()
    {
        _circle.Classes.Add("emptyIcon");
        _circle.Child = _icon;
        _title.Classes.Add("emptyTitle");
        _text.Classes.Add("emptyText");
        _action.Classes.Add("accent");
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center };
        buttons.Children.Add(_action);
        buttons.Children.Add(_second);
        var panel = new StackPanel
        {
            Spacing = 10,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16, 24),
        };
        panel.Children.Add(_circle);
        panel.Children.Add(_title);
        panel.Children.Add(_text);
        panel.Children.Add(buttons);
        Content = panel;
        Update();
    }

    /// <summary>Gets or sets the icon, an <c>Icon.*</c> resource.</summary>
    public Geometry? Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }

    /// <summary>Gets or sets the heading: what is missing.</summary>
    public string? Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }

    /// <summary>Gets or sets the help: how to fill it.</summary>
    public string? Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }

    /// <summary>Gets or sets the label of the main button; no button without it.</summary>
    public string? ActionText { get => GetValue(ActionTextProperty); set => SetValue(ActionTextProperty, value); }

    /// <summary>Gets or sets the main button's command.</summary>
    public ICommand? ActionCommand { get => GetValue(ActionCommandProperty); set => SetValue(ActionCommandProperty, value); }

    /// <summary>Gets or sets the label of a second button.</summary>
    public string? SecondActionText { get => GetValue(SecondActionTextProperty); set => SetValue(SecondActionTextProperty, value); }

    /// <summary>Gets or sets the second button's command.</summary>
    public ICommand? SecondActionCommand { get => GetValue(SecondActionCommandProperty); set => SetValue(SecondActionCommandProperty, value); }

    /// <summary>Gets or sets whether to use the small icon, for narrow columns.</summary>
    public bool IsCompact { get => GetValue(IsCompactProperty); set => SetValue(IsCompactProperty, value); }

    /// <inheritdoc />
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change?.Property.OwnerType == typeof(EmptyState))
        {
            Update();
        }
    }

    private void Update()
    {
        _icon.Data = Icon;
        _circle.Classes.Set("small", IsCompact);
        _title.Text = Title;
        _text.Text = Text;
        _text.IsVisible = !string.IsNullOrEmpty(Text);
        _action.Content = ActionText;
        _action.Command = ActionCommand;
        _action.IsVisible = ActionText is not null && ActionCommand is not null;
        _second.Content = SecondActionText;
        _second.Command = SecondActionCommand;
        _second.IsVisible = SecondActionText is not null && SecondActionCommand is not null;
    }
}

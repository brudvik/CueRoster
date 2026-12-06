using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace CueRoster.Desktop.Controls;

/// <summary>
/// A ribbon button: an icon with a label under it (large) or beside it
/// (with the <c>small</c> class), as in Office. The look is defined in
/// <c>Themes/Ribbon.axaml</c>; this class only adds the two properties.
/// </summary>
/// <remarks>
/// CueRoster draws its own ribbon instead of using a third-party control, so
/// it looks the same on Windows, Linux and macOS and stays under our control.
/// </remarks>
public class RibbonButton : Button
{
    /// <summary>Defines the <see cref="Icon"/> property.</summary>
    public static readonly StyledProperty<Geometry?> IconProperty =
        AvaloniaProperty.Register<RibbonButton, Geometry?>(nameof(Icon));

    /// <summary>Defines the <see cref="Label"/> property.</summary>
    public static readonly StyledProperty<string?> LabelProperty =
        AvaloniaProperty.Register<RibbonButton, string?>(nameof(Label));

    /// <summary>Gets or sets the icon, normally an <c>Icon.*</c> resource from <c>Themes/Icons.axaml</c>.</summary>
    public Geometry? Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    /// <summary>Gets or sets the translated label.</summary>
    public string? Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(RibbonButton);
}

/// <summary>
/// A group of ribbon buttons with its name underneath and a divider to the
/// right, like "Clipboard" or "Font" in Word.
/// </summary>
public class RibbonGroup : HeaderedContentControl
{
    /// <inheritdoc />
    protected override Type StyleKeyOverride => typeof(RibbonGroup);
}

/// <summary>
/// Converters used by the views. Kept together because each is a line or two.
/// </summary>
public static class UiConverters
{
    /// <summary>
    /// True when a number equals the converter parameter; used to show the
    /// ribbon panel of the selected tab.
    /// </summary>
    public static readonly IValueConverter IndexEquals = new FuncValueConverter<int, string?, bool>(
        (index, parameter) => int.TryParse(parameter, out var expected) && index == expected);

    /// <summary>Semi-bold when true, normal otherwise; used for halls and the next track.</summary>
    public static readonly IValueConverter BoldWhenTrue =
        new FuncValueConverter<bool, FontWeight>(bold => bold ? FontWeight.SemiBold : FontWeight.Normal);

    /// <summary>A height that fits a few lines of text when true; used for multi-line input fields.</summary>
    public static readonly IValueConverter TallWhenTrue =
        new FuncValueConverter<bool, double>(tall => tall ? 96 : 0);
}

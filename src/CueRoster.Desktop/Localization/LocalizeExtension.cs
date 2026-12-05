using Avalonia.Markup.Xaml;

namespace CueRoster.Desktop.Localization;

/// <summary>
/// XAML markup extension that inserts translated text:
/// <c>Text="{loc:Localize Tab_Home}"</c>.
/// </summary>
/// <remarks>
/// Keeps every visible string out of the XAML and in the resource files, so
/// English and Norwegian stay complete and in step.
/// </remarks>
public sealed class LocalizeExtension : MarkupExtension
{
    /// <summary>Creates an extension with no key; set <see cref="Key"/> before use.</summary>
    public LocalizeExtension()
    {
    }

    /// <summary>Creates an extension for the given resource key.</summary>
    /// <param name="key">The resource key to look up.</param>
    public LocalizeExtension(string key) => Key = key;

    /// <summary>Gets or sets the resource key to look up.</summary>
    public string Key { get; set; } = string.Empty;

    /// <inheritdoc />
    public override object ProvideValue(IServiceProvider serviceProvider) => Localizer.Get(Key);
}

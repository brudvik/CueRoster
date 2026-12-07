using Avalonia.Media;
using Avalonia.Media.Imaging;
using CueRoster.Application.Branding;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain.Branding;

namespace CueRoster.Desktop.ViewModels;

/// <summary>A colour to pick with one click.</summary>
/// <param name="Hex">The colour, <c>#RRGGBB</c>.</param>
/// <param name="Brush">The colour as a brush, for the swatch.</param>
/// <param name="Pick">Chooses the colour.</param>
public sealed record ColorSwatch(string Hex, IBrush Brush, RelayCommand Pick);

/// <summary>
/// The "logo and colour" dialog: the organiser's logo on the printed reports
/// and their colour, picked from the logo or chosen. Every change is a
/// command, so it is logged, can be undone and respects the setup lock.
/// </summary>
public sealed class EventLookViewModel : ViewModelBase, IDisposable
{
    // Strong colours that all reach 4.5:1 against white, so text in them reads on paper.
    private static readonly string[] Palette =
        [BrandColor.Default, "#B4232A", "#C2410C", "#0F7B5F", "#0E7490", "#6D28D9", "#BE185D", "#1D1F33"];

    private readonly UiContext _context;
    private Bitmap? _logo;
    private EventBranding _branding = EventBranding.None;
    private string _hexText = string.Empty;

    /// <summary>Creates the view model; call <see cref="RefreshAsync"/> before showing it.</summary>
    /// <param name="context">Sends the commands and shows errors.</param>
    public EventLookViewModel(UiContext context)
    {
        _context = context;
        ChooseLogoCommand = new RelayCommand(() => _context.RunAsync(ChooseLogoAsync));
        RemoveLogoCommand = new RelayCommand(() => _context.RunAsync(() => ChangeAsync(new SetEventLogo(null))), () => HasLogo);
        UseLogoColorCommand = new RelayCommand(() => _context.RunAsync(() => ChangeAsync(new SetEventAccent(null))));
        ApplyHexCommand = new RelayCommand(() => _context.RunAsync(ApplyHexAsync));
        Swatches = [.. Palette.Select(hex => new ColorSwatch(
            hex, new SolidColorBrush(Color.Parse(hex)), new RelayCommand(() => _context.RunAsync(() => ChangeAsync(new SetEventAccent(hex))))))];
    }

    /// <summary>Gets the command that picks a picture as the logo.</summary>
    public RelayCommand ChooseLogoCommand { get; }

    /// <summary>Gets the command that removes the logo (CueRoster's is printed instead).</summary>
    public RelayCommand RemoveLogoCommand { get; }

    /// <summary>Gets the command that goes back to the logo's colour.</summary>
    public RelayCommand UseLogoColorCommand { get; }

    /// <summary>Gets the command that uses the colour typed in <see cref="HexText"/>.</summary>
    public RelayCommand ApplyHexCommand { get; }

    /// <summary>Gets the colours offered with one click.</summary>
    public IReadOnlyList<ColorSwatch> Swatches { get; }

    /// <summary>Gets the logo, or <see langword="null"/> when there is none (CueRoster's is shown).</summary>
    public Bitmap? Logo => _logo;

    /// <summary>
    /// Gets whether the event has a logo, even one whose picture is missing
    /// on this computer, so that it can still be removed.
    /// </summary>
    public bool HasLogo => _branding.LogoFileName is not null;

    /// <summary>Gets whether CueRoster's logo is printed, because the event has none.</summary>
    public bool ShowsCueRosterLogo => _logo is null;

    /// <summary>Gets the line under the preview: the logo's file name, or what is printed without one.</summary>
    public string LogoText => _branding.LogoFileName is not { } name
        ? Localizer.Get("Look_NoLogo")
        : _logo is null ? Localizer.Format("Look_LogoMissing", name) : name;

    /// <summary>Gets the colour reports use now.</summary>
    public IBrush AccentBrush => Brush(_branding.Accent);

    /// <summary>Gets the colour picked from the logo (CueRoster's blue without one).</summary>
    public IBrush LogoAccentBrush => Brush(_branding.LogoAccent ?? BrandColor.Default);

    /// <summary>Gets whether the logo's own colour is used (no colour chosen).</summary>
    public bool UsesLogoColor => _branding.ChosenAccent is null;

    /// <summary>Gets what the "from the logo" choice means right now.</summary>
    public string LogoColorText => _branding.LogoAccent is { } accent
        ? Localizer.Format("Look_FromLogo", accent)
        : Localizer.Get(HasLogo ? "Look_LogoWithoutColor" : "Look_DefaultColor");

    /// <summary>Gets or sets a colour typed by hand, such as <c>#1425D4</c>.</summary>
    public string HexText
    {
        get => _hexText;
        set => SetProperty(ref _hexText, value);
    }

    /// <summary>Reads the event's logo and colours again.</summary>
    /// <returns>A task that completes when the dialog shows them.</returns>
    public async Task RefreshAsync()
    {
        _branding = await _context.Query(new GetEventBranding()).ConfigureAwait(true);
        _logo?.Dispose();
        _logo = LoadPreview(_branding.LogoPath);
        HexText = _branding.ChosenAccent ?? string.Empty;
        foreach (var name in new[]
                 {
                     nameof(Logo), nameof(HasLogo), nameof(ShowsCueRosterLogo), nameof(LogoText), nameof(AccentBrush),
                     nameof(LogoAccentBrush), nameof(UsesLogoColor), nameof(LogoColorText),
                 })
        {
            OnPropertyChanged(name);
        }

        RemoveLogoCommand.RaiseCanExecuteChanged();
    }

    /// <inheritdoc />
    public void Dispose() => _logo?.Dispose();

    private async Task ChooseLogoAsync()
    {
        if (await _context.Ui.PickLogoAsync().ConfigureAwait(true) is not { } path)
        {
            return;
        }

        var logo = await _context.Send(new ImportLogo(path)).ConfigureAwait(true);
        await ChangeAsync(new SetEventLogo(logo)).ConfigureAwait(true);
    }

    private async Task ApplyHexAsync()
    {
        if (!BrandColor.IsValid(HexText))
        {
            await _context.Ui.ShowMessageAsync(Localizer.Get("Error_Title"), Localizer.Get("Error_InvalidColor")).ConfigureAwait(true);
            return;
        }

        await ChangeAsync(new SetEventAccent(HexText)).ConfigureAwait(true);
    }

    private async Task ChangeAsync<T>(Application.Messaging.ICommand<T> command)
    {
        await _context.Send(command).ConfigureAwait(true);
        await RefreshAsync().ConfigureAwait(true);
    }

    private static SolidColorBrush Brush(string hex) =>
        new(Color.TryParse(hex, out var color) ? color : Color.Parse(BrandColor.Default));

    // The preview needs a small picture only; decoding to 400 pixels keeps a large logo from using much memory.
    // The path comes from GetEventBranding, which leaves out a logo whose size or shape is unsafe to decode.
    private static Bitmap? LoadPreview(string? path)
    {
        if (path is null || !File.Exists(path))
        {
            return null;
        }

        try
        {
            using var stream = File.OpenRead(path);
            return Bitmap.DecodeToWidth(stream, 400);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or InvalidOperationException)
        {
            return null;
        }
    }
}

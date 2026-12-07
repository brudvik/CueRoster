using CueRoster.Application.Display;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// Hall screens: opening one, and sharing this computer's on the network.
public sealed partial class MainViewModel
{
    private ILiveStatusChannel _liveStatus = null!;
    private LiveStatusSharer? _sharer;

    /// <summary>
    /// Gets the command that opens a hall screen. It works without an open
    /// event too: a computer at the entrance can follow a zone run elsewhere.
    /// </summary>
    public RelayCommand OpenHallScreenCommand { get; private set; } = null!;

    /// <summary>Gets the new-version section: looking, downloading and offering a restart.</summary>
    public UpdatesViewModel Updates { get; private set; } = null!;

    /// <summary>Gets the standby section: following another computer and taking over its zone.</summary>
    public StandbyViewModel Standby { get; private set; } = null!;

    /// <summary>Gets the command that shows every keyboard shortcut (F1).</summary>
    public RelayCommand ShowShortcutsCommand { get; private set; } = null!;

    /// <summary>Gets the command that shows the About dialog.</summary>
    public RelayCommand ShowAboutCommand { get; private set; } = null!;

    /// <summary>The keyboard shortcuts, translated, as shown by F1.</summary>
    private IReadOnlyList<ShortcutLine> Shortcuts() =>
    [
        new(Localizer.Get("Keys_Show"), string.Empty, IsHeading: true),
        new(Localizer.Get("Keys_Space"), Localizer.Get("Keys_Go")),
        new("Esc Esc", Localizer.Get("Keys_Fade")),
        new("Ctrl+1 … 9", Localizer.Get("Keys_Favorites")),
        new("Page Down / Page Up", Localizer.Get(Settings.PresenterKeys ? "Keys_Presenter" : "Keys_PresenterOff")),
        new(Localizer.Get("Keys_Document"), string.Empty, IsHeading: true),
        new("Ctrl+N", Localizer.Get("Cmd_New")),
        new("Ctrl+O", Localizer.Get("Cmd_Open")),
        new("Ctrl+S", Localizer.Get("Cmd_Save")),
        new("Ctrl+Shift+S", Localizer.Get("Cmd_SaveAs")),
        new("Ctrl+Z", Localizer.Get("Cmd_Undo")),
        new("Ctrl+Y", Localizer.Get("Cmd_Redo")),
        new(Localizer.Get("Keys_Other"), string.Empty, IsHeading: true),
        new("F1", Localizer.Get("Keys_Help")),
        new("F5", Localizer.Get("Keys_Mode")),
        new("F11", Localizer.Get("Keys_HallFullScreen")),
        new(Localizer.Get("Keys_DoubleClick"), Localizer.Get("Keys_DoubleClickText")),
    ];

    private void InitializeScreens(ILiveStatusChannel liveStatus)
    {
        ShowShortcutsCommand = new RelayCommand(() => _context.Ui.ShowShortcutsAsync(Shortcuts()));
        ShowAboutCommand = new RelayCommand(() => _context.Ui.ShowAboutAsync());
        _liveStatus = liveStatus;
        Updates = new UpdatesViewModel(_context);
        Standby = new StandbyViewModel(_context, liveStatus, Playback.AfterTakeOverAsync);
        _sharer = new LiveStatusSharer(_context, liveStatus, () => Settings.ShareLiveStatus);
        OpenHallScreenCommand = new RelayCommand(() =>
        {
            _context.Ui.OpenHallScreen(new HallScreenViewModel(_context, _liveStatus));
            return Task.CompletedTask;
        });
    }
}

/// <summary>One line in the keyboard shortcut overview.</summary>
/// <param name="Keys">The keys, such as "Ctrl+S", or a heading's text.</param>
/// <param name="Text">What they do.</param>
/// <param name="IsHeading">Whether the line is a group heading.</param>
public sealed record ShortcutLine(string Keys, string Text, bool IsHeading = false)
{
    /// <summary>Gets whether the line is a shortcut, not a heading.</summary>
    public bool IsKey => !IsHeading;
}

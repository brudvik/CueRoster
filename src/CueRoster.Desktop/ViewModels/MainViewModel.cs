using Avalonia.Threading;
using CueRoster.Application.Display;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Application.Settings;
using CueRoster.Application.Session;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

/// <summary>
/// The main window's view model: owns the parts of the window, keeps them in
/// step with the open event, and holds the document commands (in
/// <c>MainViewModel.Document.cs</c>).
/// </summary>
public sealed partial class MainViewModel : ViewModelBase, IDisposable
{
    private readonly UiContext _context;
    private readonly IEventSession _session;
    private readonly Action<ThemeChoice> _applyTheme;
    private DocumentState _document = new(false, null, null, null, null, false, string.Empty, null);
    private Page _page = Page.Program;
    private int _ribbonTab;
    private bool _refreshQueued;

    /// <summary>Creates the view model.</summary>
    /// <param name="context">Dispatcher and dialogs.</param>
    /// <param name="session">
    /// Only its <see cref="IEventSession.Changed"/> notification is used, to know
    /// when to refresh; all data is read through queries.
    /// </param>
    /// <param name="applyTheme">Switches light and dark mode.</param>
    /// <param name="devices">Lists the sound outputs for the settings.</param>
    /// <param name="liveStatus">Shares hall screens on the local network.</param>
    public MainViewModel(
        UiContext context, IEventSession session, Action<ThemeChoice> applyTheme, IAudioDevices devices, ILiveStatusChannel liveStatus)
    {
        ArgumentNullException.ThrowIfNull(session);
        _context = context;
        _session = session;
        _applyTheme = applyTheme;
        Navigation = new NavigationViewModel(context);
        Program = new ProgramViewModel(context);
        Teams = new TeamsViewModel(context);
        Favorites = new FavoritesViewModel(context);
        ChangeLog = new ChangeLogViewModel(context);
        Check = new CheckViewModel(context);
        Sequence = new SequenceViewModel(context);
        Playback = new PlaybackViewModel(context);
        Settings = new SettingsViewModel(context, devices, applyTheme);
        Outputs = new Outputs.OutputsViewModel(context, devices);

        Navigation.ZoneChosen += async (_, zone) =>
        {
            CurrentPage = Page.Program;
            await Program.ShowZoneAsync(zone).ConfigureAwait(true);
        };
        Playback.CueChanged += (_, status) => Program.ShowStatus(status);
        Playback.ScheduleRefreshed += async (_, _) => await Program.RefreshScheduleAsync().ConfigureAwait(true);
        _session.Changed += OnSessionChanged;
        WirePages();

        InitializeDocumentCommands();
        InitializeScreens(liveStatus);
        ShowProgramCommand = new RelayCommand(() => ShowPage(Page.Program));
        ShowTeamsCommand = new RelayCommand(() => ShowPage(Page.Teams));
        ShowChangeLogCommand = new RelayCommand(() => ShowPage(Page.ChangeLog));
        ShowCheckCommand = new RelayCommand(() => ShowPage(Page.Check));
        LightCommand = new RelayCommand(() => Theme(ThemeChoice.Light));
        DarkCommand = new RelayCommand(() => Theme(ThemeChoice.Dark));
        SystemThemeCommand = new RelayCommand(() => Theme(ThemeChoice.System));
    }

    /// <summary>Gets the navigation pane.</summary>
    public NavigationViewModel Navigation { get; }

    /// <summary>Gets the program page.</summary>
    public ProgramViewModel Program { get; }

    /// <summary>Gets the Teams page.</summary>
    public TeamsViewModel Teams { get; }

    /// <summary>Gets the favorites list.</summary>
    public FavoritesViewModel Favorites { get; }

    /// <summary>Gets the change log page.</summary>
    public ChangeLogViewModel ChangeLog { get; }

    /// <summary>Gets the check page.</summary>
    public CheckViewModel Check { get; }

    /// <summary>Gets the playback panel.</summary>
    public PlaybackViewModel Playback { get; }

    /// <summary>Gets this computer's settings (on the File page).</summary>
    public SettingsViewModel Settings { get; }

    /// <summary>Gets whether an event is open.</summary>
    public bool HasEvent => _document.IsOpen;

    /// <summary>Gets whether no event is open (the welcome page shows).</summary>
    public bool HasNoEvent => !_document.IsOpen;

    /// <summary>Gets the window title: a dot in front for unsaved changes, the event name and the app name.</summary>
    public string WindowTitle => _document.Name is { } name
        ? $"{(_document.HasUnsavedChanges ? "● " : string.Empty)}{name} – {Localizer.Get("App_Title")}"
        : Localizer.Get("App_Title");

    /// <summary>Gets the status bar text.</summary>
    public string StatusText => !_document.IsOpen
        ? Localizer.Get("Status_Ready")
        : _document.HasUnsavedChanges ? Localizer.Get("Status_Unsaved")
        : _savedSize is { } size && size.Path == _document.FilePath ? Localizer.Format("Status_SavedSize", size.Text)
        : Localizer.Get("Status_Saved");

    /// <summary>Gets or sets the page in the middle of the window.</summary>
    public Page CurrentPage
    {
        get => _page;
        set
        {
            if (SetProperty(ref _page, value))
            {
                OnPropertyChanged(nameof(IsProgramPage));
                OnPropertyChanged(nameof(IsTeamsPage));
                OnPropertyChanged(nameof(IsChangeLogPage));
                OnPropertyChanged(nameof(IsCheckPage));
            }
        }
    }

    /// <summary>Gets whether the program page shows.</summary>
    public bool IsProgramPage => HasEvent && _page == Page.Program;

    /// <summary>Gets whether the Teams page shows.</summary>
    public bool IsTeamsPage => HasEvent && _page == Page.Teams;

    /// <summary>Gets whether the change log page shows.</summary>
    public bool IsChangeLogPage => HasEvent && _page == Page.ChangeLog;

    /// <summary>Gets whether the check page shows.</summary>
    public bool IsCheckPage => HasEvent && _page == Page.Check;

    /// <summary>
    /// Gets or sets the selected ribbon tab (0 Home, 1 Event, 2 Teams, 3 Program, 4 View).
    /// The Teams tab shows the Teams page and the Home, Event and Program tabs the program,
    /// so the buttons always act on what is visible.
    /// </summary>
    public int RibbonTab
    {
        get => _ribbonTab;
        set
        {
            if (SetProperty(ref _ribbonTab, value))
            {
                CurrentPage = value switch
                {
                    2 => Page.Teams,
                    4 => CurrentPage,
                    _ => Page.Program,
                };
            }
        }
    }

    /// <summary>Gets the command that shows the program page.</summary>
    public RelayCommand ShowProgramCommand { get; }

    /// <summary>Gets the command that shows the Teams page.</summary>
    public RelayCommand ShowTeamsCommand { get; }

    /// <summary>Gets the command that shows the change log.</summary>
    public RelayCommand ShowChangeLogCommand { get; }

    /// <summary>Gets the command that shows the check page.</summary>
    public RelayCommand ShowCheckCommand { get; }

    /// <summary>Gets the command that switches to light mode.</summary>
    public RelayCommand LightCommand { get; }

    /// <summary>Gets the command that switches to dark mode.</summary>
    public RelayCommand DarkCommand { get; }

    /// <summary>Gets the command that follows the operating system's mode.</summary>
    public RelayCommand SystemThemeCommand { get; }

    /// <summary>Loads everything once at start-up, opening <paramref name="filePath"/> if given.</summary>
    /// <param name="filePath">An event file from the command line, or <see langword="null"/>.</param>
    /// <returns>A task that completes when loaded.</returns>
    public async Task InitializeAsync(string? filePath)
    {
        await RefreshAllAsync().ConfigureAwait(true);
        StartAutosave();
        if (await OfferRecoveryAsync().ConfigureAwait(true))
        {
            return;
        }

        if (filePath is not null)
        {
            await _context.RunAsync(() => _context.Send(new Application.Persistence.OpenEvent(filePath))).ConfigureAwait(true);
        }
    }

    /// <summary>Stops the playback panel's timer and listening to the session.</summary>
    public void Dispose()
    {
        _session.Changed -= OnSessionChanged;
        _autosave?.Stop();
        _sharer?.Dispose();
        Standby.Dispose();
        Updates.Dispose();
        Playback.Dispose();
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        // A command may change the session several times (open + set
        // operator); refresh once, after the command has finished.
        if (_refreshQueued)
        {
            return;
        }

        _refreshQueued = true;
        Dispatcher.UIThread.Post(async () =>
        {
            _refreshQueued = false;
            await RefreshAllAsync().ConfigureAwait(true);
        });
    }

    private async Task RefreshAllAsync()
    {
        var previous = _document;
        _document = await _context.Query(new GetDocumentState()).ConfigureAwait(true);
        foreach (var name in new[]
                 {
                     nameof(HasEvent), nameof(HasNoEvent), nameof(WindowTitle), nameof(StatusText), nameof(FileText),
                     nameof(IsProgramPage), nameof(IsTeamsPage), nameof(IsChangeLogPage), nameof(IsCheckPage), nameof(OperatorName), nameof(EventName),
                     nameof(IsSetupLocked),
                 })
        {
            OnPropertyChanged(name);
        }

        var open = _document.IsOpen;
        if (!open)
        {
            Mode.IsShowMode = false; // the next event opens ready to prepare
        }

        foreach (PageViewModel page in new PageViewModel[] { Navigation, Program, Teams, Favorites, ChangeLog, Check, Sequence, Playback })
        {
            await page.RefreshAsync(open).ConfigureAwait(true);
        }

        // Ask for the zone (and so on) whenever another event is in front,
        // also when one event replaces another without being closed first.
        if (open && (!previous.IsOpen || previous.Event != _document.Event))
        {
            await PrepareMachineAsync().ConfigureAwait(true);
        }

        await RefreshUndoStateAsync().ConfigureAwait(true);
        RaiseDocumentCanExecute();
    }

    private Task ShowPage(Page page)
    {
        CurrentPage = page;
        return Task.CompletedTask;
    }

    private async Task Theme(ThemeChoice choice)
    {
        _applyTheme(choice);
        var value = choice switch { ThemeChoice.Light => "light", ThemeChoice.Dark => "dark", _ => null };
        Settings.ShowTheme(value);
        await _context.RunAsync(() => _context.Send(new SetThemePreference(value))).ConfigureAwait(true);
    }
}

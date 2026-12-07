using CueRoster.Application.Events;
using CueRoster.Application.Persistence;
using CueRoster.Application.Settings;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// The File page (backstage) and document commands: new, open, save, close.
public sealed partial class MainViewModel
{
    private bool _isBackstageOpen;

    /// <summary>Gets or sets whether the File page (backstage) covers the window.</summary>
    public bool IsBackstageOpen
    {
        get => _isBackstageOpen;
        set
        {
            // Settings list the sound outputs, which takes a moment, so they
            // are read when the File page opens rather than after every change.
            if (SetProperty(ref _isBackstageOpen, value) && value)
            {
                _ = _context.RunAsync(() => Settings.RefreshAsync(HasEvent));
            }
        }
    }

    // The last save's file and size, for the status bar; another file (opened or saved as) hides it.
    private (string Path, string Text)? _savedSize;

    /// <summary>Gets where the event is saved and how large the file is, or that it has not been saved yet.</summary>
    public string FileText => _document.FilePath is not { } path ? Localizer.Get("File_NotSaved")
        : FileSize(path) is { } size ? $"{path} ({size})"
        : path;

    // The file's size, read from the disk once per file: this text is refreshed
    // after every command, and a file on a slow network share must not stall the UI.
    private (string? Path, string? Text) _fileSize;

    private string? FileSize(string path)
    {
        if (_fileSize.Path != path)
        {
            _fileSize = (path, SizeText.OfFile(path));
        }

        return _fileSize.Text;
    }

    /// <summary>Gets the event's name, or empty when none is open.</summary>
    public string EventName => _document.Name ?? string.Empty;

    /// <summary>Gets who is at the controls (written to the change log).</summary>
    public string OperatorName => _document.OperatorName;

    /// <summary>Gets the command that opens the File page.</summary>
    public RelayCommand OpenBackstageCommand { get; private set; } = null!;

    /// <summary>Gets the command that closes the File page.</summary>
    public RelayCommand CloseBackstageCommand { get; private set; } = null!;

    /// <summary>Gets the command that creates a new event.</summary>
    public RelayCommand NewCommand { get; private set; } = null!;

    /// <summary>Gets the command that opens a <c>.cueroster</c> file.</summary>
    public RelayCommand OpenCommand { get; private set; } = null!;

    /// <summary>Gets the command that saves the event.</summary>
    public RelayCommand SaveCommand { get; private set; } = null!;

    /// <summary>Gets the command that saves the event under a new name.</summary>
    public RelayCommand SaveAsCommand { get; private set; } = null!;

    /// <summary>Gets the command that closes the event.</summary>
    public RelayCommand CloseCommand { get; private set; } = null!;

    /// <summary>Gets the command that renames the event.</summary>
    public RelayCommand RenameEventCommand { get; private set; } = null!;

    /// <summary>Gets the command that shows the dialog for the event's logo and colour.</summary>
    public RelayCommand EventLookCommand { get; private set; } = null!;

    /// <summary>Gets the command that sets who is at the controls.</summary>
    public RelayCommand SetOperatorCommand { get; private set; } = null!;

    /// <summary>
    /// Asks about unsaved changes before the window closes.
    /// </summary>
    /// <returns><see langword="true"/> when the window may close.</returns>
    public async Task<bool> CanCloseAsync()
    {
        var canClose = false;
        await _context.RunAsync(async () => canClose = await ConfirmDiscardAsync().ConfigureAwait(true)).ConfigureAwait(true);
        return canClose;
    }

    private void InitializeDocumentCommands()
    {
        OpenBackstageCommand = new RelayCommand(() => SetBackstage(true));
        CloseBackstageCommand = new RelayCommand(() => SetBackstage(false));
        NewCommand = DocumentCommand(NewAsync);
        DemoCommand = DocumentCommand(OpenDemoAsync);
        OpenCommand = DocumentCommand(OpenAsync);
        SaveCommand = DocumentCommand(() => SaveAsync(_document.FilePath), () => HasEvent);
        SaveAsCommand = DocumentCommand(() => SaveAsync(null), () => HasEvent);
        CloseCommand = DocumentCommand(CloseAsync, () => HasEvent);
        RenameEventCommand = DocumentCommand(RenameEventAsync, () => HasEvent);
        SetOperatorCommand = DocumentCommand(SetOperatorAsync, () => HasEvent);
        SaveZonePackageCommand = DocumentCommand(SaveZonePackageAsync, () => HasEvent);
        MergeZonePackageCommand = DocumentCommand(MergeZonePackageAsync, () => HasEvent);
        CreateShowCommands();
        PrintProgramCommand = DocumentCommand(PrintProgramAsync, () => HasEvent);
        PrintJuryProgramCommand = DocumentCommand(PrintJuryProgramAsync, () => HasEvent);
        EventLookCommand = DocumentCommand(ShowEventLookAsync, () => HasEvent);
        ExportChangeLogCommand = DocumentCommand(ExportChangeLogAsync, () => HasEvent);
        PrintSpeakerScriptCommand = DocumentCommand(PrintSpeakerScriptAsync, () => HasEvent);
        PrintTimeReportCommand = DocumentCommand(PrintTimeReportAsync, () => HasEvent);
    }

    private RelayCommand DocumentCommand(Func<Task> action, Func<bool>? canExecute = null) =>
        new(() => _context.RunAsync(action), canExecute);

    private void RaiseDocumentCanExecute()
    {
        foreach (var command in new[] { SaveCommand, SaveAsCommand, CloseCommand, RenameEventCommand, SetOperatorCommand, SaveZonePackageCommand,
                     ToggleLockCommand, UndoCommand, RedoCommand, PrintProgramCommand, ExportChangeLogCommand, PrintSpeakerScriptCommand,
                     PrintTimeReportCommand, SoundCheckCommand, OpenSequenceCommand, PrintJuryProgramCommand, EventLookCommand, MergeZonePackageCommand })
        {
            command.RaiseCanExecuteChanged();
        }
    }

    private Task SetBackstage(bool open)
    {
        IsBackstageOpen = open;
        return Task.CompletedTask;
    }

    private async Task NewAsync()
    {
        if (!await ConfirmDiscardAsync().ConfigureAwait(true))
        {
            return;
        }

        var remembered = await _context.Query(new GetRememberedNames()).ConfigureAwait(true);
        if (await _context.Ui.AskNewEventAsync(remembered.Halls).ConfigureAwait(true) is { } choice)
        {
            await CreateEventAsync(choice).ConfigureAwait(true);
        }
    }

    private async Task OpenAsync()
    {
        if (!await ConfirmDiscardAsync().ConfigureAwait(true)
            || await _context.Ui.PickEventToOpenAsync().ConfigureAwait(true) is not { } path)
        {
            return;
        }

        await _context.Send(new OpenEvent(path)).ConfigureAwait(true);
        await _context.Send(new RememberEventNames()).ConfigureAwait(true);
        IsBackstageOpen = false;
    }

    /// <summary>Saves to <paramref name="path"/>, or asks where when it is <see langword="null"/>.</summary>
    private async Task<bool> SaveAsync(string? path)
    {
        path ??= await _context.Ui.PickEventToSaveAsync(_document.Name ?? Localizer.Get("File_DefaultName")).ConfigureAwait(true);
        if (path is null)
        {
            return false;
        }

        var result = await _context.Send(new SaveEvent(path)).ConfigureAwait(true);
        _savedSize = (result.Path, SizeText.Format(result.Size));
        _fileSize = _savedSize.Value;
        await _context.Send(new RememberEventNames()).ConfigureAwait(true);
        OnPropertyChanged(nameof(StatusText));
        IsBackstageOpen = false;
        if (result.MissingAudio.Count > 0)
        {
            await _context.Ui.ShowMessageAsync(
                Localizer.Get("Cmd_Save"),
                Localizer.Format("File_MissingAudio", result.MissingAudio.Count)).ConfigureAwait(true);
        }

        return true;
    }

    private async Task CloseAsync()
    {
        if (await ConfirmDiscardAsync().ConfigureAwait(true))
        {
            await _context.Send(new CloseEvent()).ConfigureAwait(true);
            IsBackstageOpen = false;
        }
    }

    private async Task RenameEventAsync()
    {
        // The date is asked here too: without it the schedule cannot tell the
        // event day from a rehearsal the evening before.
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        var values = await _context.Ui.PromptAsync(
            Localizer.Get("Cmd_RenameEvent"),
            new InputField(Localizer.Get("Field_EventName"), _document.Name ?? string.Empty),
            new InputField(Localizer.Get("NewEvent_Date"), _document.Date?.ToString("d", culture) ?? string.Empty,
                culture.DateTimeFormat.ShortDatePattern)).ConfigureAwait(true);
        if (values is null)
        {
            return;
        }

        DateOnly? date = null;
        if (values[1].Length > 0)
        {
            if (!DateOnly.TryParse(values[1], culture, out var parsed))
            {
                await _context.Ui.ShowMessageAsync(Localizer.Get("Error_Title"), Localizer.Get("Error_InvalidDate")).ConfigureAwait(true);
                return;
            }

            date = parsed;
        }

        if (values[0] != _document.Name)
        {
            await _context.Send(new RenameEvent(values[0])).ConfigureAwait(true);
        }

        if (date != _document.Date)
        {
            await _context.Send(new SetEventDate(date)).ConfigureAwait(true);
        }
    }

    private async Task ShowEventLookAsync()
    {
        using var look = new EventLookViewModel(_context);
        await look.RefreshAsync().ConfigureAwait(true);
        await _context.Ui.ShowEventLookAsync(look).ConfigureAwait(true);
    }

    private async Task SetOperatorAsync()
    {
        var values = await _context.Ui.PromptAsync(
            Localizer.Get("Cmd_Operator"),
            new InputField(Localizer.Get("Field_OperatorName"), _document.OperatorName)).ConfigureAwait(true);
        if (values is not null)
        {
            await _context.Send(new SetOperator(values[0], _document.OperatorZone)).ConfigureAwait(true);
            await _context.Send(new SetOperatorNamePreference(values[0])).ConfigureAwait(true);
        }
    }

    /// <summary>
    /// Asks whether to save unsaved changes. Returns <see langword="false"/>
    /// when the user cancels (or saving is cancelled), so nothing is lost.
    /// </summary>
    private async Task<bool> ConfirmDiscardAsync()
    {
        if (!_document.IsOpen || !_document.HasUnsavedChanges)
        {
            return true;
        }

        var choice = await _context.Ui.ConfirmAsync(
            Localizer.Get("Cmd_Save"), Localizer.Format("Confirm_SaveChanges", _document.Name), allowCancel: true)
            .ConfigureAwait(true);
        return choice switch
        {
            DialogChoice.Yes => await SaveAsync(_document.FilePath).ConfigureAwait(true),
            DialogChoice.No => true,
            _ => false,
        };
    }
}

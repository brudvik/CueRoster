namespace CueRoster.Desktop.ViewModels.Infrastructure;

/// <summary>The answer to a question with Yes, No and Cancel.</summary>
public enum DialogChoice
{
    /// <summary>The user chose Yes (or OK).</summary>
    Yes,

    /// <summary>The user chose No.</summary>
    No,

    /// <summary>The user cancelled or closed the dialog.</summary>
    Cancel,
}

/// <summary>One text field in an input dialog.</summary>
/// <param name="Label">The translated label shown above the field.</param>
/// <param name="Value">The starting value.</param>
/// <param name="Hint">Optional translated hint shown inside the empty field, such as "m:ss".</param>
/// <param name="Multiline">Whether the field takes several lines of text (Enter starts a new line).</param>
public sealed record InputField(string Label, string Value = "", string? Hint = null, bool Multiline = false)
{
    /// <summary>Gets values to suggest as the user types, such as the classes already used; free text is still allowed.</summary>
    public IReadOnlyList<string>? Suggestions { get; init; }

    /// <summary>
    /// Gets names offered as the user types, filtered to those containing the
    /// text, such as clubs seen before. Unlike <see cref="Suggestions"/> there
    /// is no drop-down to open, so a long list stays out of the way.
    /// </summary>
    public IReadOnlyList<string>? Completions { get; init; }
}

/// <summary>What a new event starts with, from the new-event dialog.</summary>
/// <param name="Name">The event's name.</param>
/// <param name="Date">The day of the event, if known.</param>
/// <param name="Hall">The name of the hall.</param>
/// <param name="Floors">How many floors (zones) the hall has, each with its own program.</param>
/// <param name="Template">An earlier event to start from, or <see langword="null"/> to start empty.</param>
/// <param name="KeepTeams">Whether the earlier event's teams, entries and music come along.</param>
public sealed record NewEventChoice(string Name, DateOnly? Date, string Hall, int Floors, string? Template = null, bool KeepTeams = true);

/// <summary>
/// Dialogs and file pickers. View models ask through this interface, so they
/// never touch windows and can be tested without a screen.
/// </summary>
public interface IUserInteraction
{
    /// <summary>Asks for one or more values.</summary>
    /// <param name="title">The dialog title.</param>
    /// <param name="fields">The fields, in order.</param>
    /// <returns>The values in field order, or <see langword="null"/> when cancelled.</returns>
    Task<IReadOnlyList<string>?> PromptAsync(string title, params InputField[] fields);

    /// <summary>Asks for a new event's name, date, hall and number of floors.</summary>
    /// <returns>The choices, or <see langword="null"/> when cancelled.</returns>
    /// <param name="halls">Hall names to offer as the user types.</param>
    Task<NewEventChoice?> AskNewEventAsync(IReadOnlyList<string> halls);

    /// <summary>Shows a message with an OK button.</summary>
    /// <param name="title">The dialog title.</param>
    /// <param name="message">The message.</param>
    /// <returns>A task that completes when the dialog closes.</returns>
    Task ShowMessageAsync(string title, string message);

    /// <summary>Asks a question.</summary>
    /// <param name="title">The dialog title.</param>
    /// <param name="message">The question.</param>
    /// <param name="allowCancel">Whether to offer Cancel as well as Yes and No.</param>
    /// <returns>The choice.</returns>
    Task<DialogChoice> ConfirmAsync(string title, string message, bool allowCancel);

    /// <summary>Asks the user to pick one of several options.</summary>
    /// <param name="title">The dialog title.</param>
    /// <param name="message">What to choose.</param>
    /// <param name="options">The translated options.</param>
    /// <returns>The index chosen, or <see langword="null"/> when cancelled.</returns>
    Task<int?> ChooseAsync(string title, string message, IReadOnlyList<string> options);

    /// <summary>Asks for a <c>.cueroster</c> file to open.</summary>
    /// <returns>The path, or <see langword="null"/> when cancelled.</returns>
    Task<string?> PickEventToOpenAsync();

    /// <summary>Asks where to save a <c>.cueroster</c> file.</summary>
    /// <param name="suggestedName">The suggested file name without extension.</param>
    /// <returns>The path, or <see langword="null"/> when cancelled.</returns>
    Task<string?> PickEventToSaveAsync(string suggestedName);

    /// <summary>Asks where to save a report, as PDF or (when allowed) CSV.</summary>
    /// <param name="suggestedName">The suggested file name without extension.</param>
    /// <param name="allowCsv">Whether CSV is offered as well as PDF.</param>
    /// <returns>The path (its extension tells the format), or <see langword="null"/> when cancelled.</returns>
    Task<string?> PickReportToSaveAsync(string suggestedName, bool allowCsv);

    /// <summary>Asks for a registration list (.csv or .xlsx).</summary>
    /// <returns>The path, or <see langword="null"/> when cancelled.</returns>
    Task<string?> PickSheetAsync();

    /// <summary>Asks for a folder.</summary>
    /// <param name="title">What the folder is for.</param>
    /// <returns>The path, or <see langword="null"/> when cancelled.</returns>
    Task<string?> PickFolderAsync(string title);

    /// <summary>Opens a hall screen in a window of its own, to drag to a projector or TV.</summary>
    /// <param name="screen">The screen; it is disposed when its window closes.</param>
    void OpenHallScreen(HallScreenViewModel screen);

    /// <summary>Shows the track editor (title, start and end on the waveform).</summary>
    /// <param name="editor">The track being edited.</param>
    /// <returns><see langword="true"/> when the user pressed OK.</returns>
    Task<bool> EditTrackAsync(TrimEditorViewModel editor);

    /// <summary>Shows the sound check; it stops when the window closes.</summary>
    /// <param name="check">The sound check.</param>
    /// <returns>A task that completes when the window is closed.</returns>
    Task ShowSoundCheckAsync(SoundCheckViewModel check);

    /// <summary>
    /// Shows the Sequence window, or brings it to the front when it is open.
    /// It does not block the main window, so the show can go on.
    /// </summary>
    /// <param name="sequence">The Sequence page.</param>
    void ShowSequence(SequenceViewModel sequence);

    /// <summary>Shows the show outputs window, or brings it to the front when it is open. It does not block.</summary>
    /// <param name="outputs">The window's content.</param>
    void ShowOutputs(Outputs.OutputsViewModel outputs);

    /// <summary>Shows the keyboard shortcuts.</summary>
    /// <param name="lines">The shortcuts and headings.</param>
    /// <returns>A task that completes when the window is closed.</returns>
    Task ShowShortcutsAsync(IReadOnlyList<ShortcutLine> lines);

    /// <summary>Shows the About dialog.</summary>
    /// <returns>A task that completes when the window is closed.</returns>
    Task ShowAboutAsync();

    /// <summary>Shows the dialog for the event's logo and colour.</summary>
    /// <param name="look">The dialog's content.</param>
    /// <returns>A task that completes when the window is closed.</returns>
    Task ShowEventLookAsync(EventLookViewModel look);

    /// <summary>Asks for a picture to use as the event's logo.</summary>
    /// <returns>The path, or <see langword="null"/> when cancelled.</returns>
    Task<string?> PickLogoAsync();

    /// <summary>Asks for one or more music files.</summary>
    /// <returns>The paths; empty when cancelled.</returns>
    Task<IReadOnlyList<string>> PickAudioFilesAsync();
}

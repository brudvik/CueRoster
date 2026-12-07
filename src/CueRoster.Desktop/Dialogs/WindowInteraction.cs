using Avalonia.Controls;
using Avalonia.Platform.Storage;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Desktop.Views;

namespace CueRoster.Desktop.Dialogs;

/// <summary>
/// <see cref="IUserInteraction"/> with real dialogs and the operating
/// system's file pickers, owned by the main window.
/// </summary>
/// <param name="owner">The window dialogs belong to.</param>
public sealed class WindowInteraction(Window owner) : IUserInteraction
{
    /// <summary>
    /// The window a dialog belongs to: the one the operator works in (such as
    /// the Sequence window), so a message is never hidden behind it.
    /// </summary>
    private Window Owner =>
        (Avalonia.Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?
            .Windows.FirstOrDefault(w => w.IsActive && w.IsVisible) ?? owner;

    // mp3, wav and flac are decoded by miniaudio; m4a and aac (AAC) by the
    // operating system, or by ffmpeg on Linux.
    private static readonly string[] AudioPatterns =
        ["*.mp3", "*.wav", "*.flac", "*.m4a", "*.aac", "*.MP3", "*.WAV", "*.FLAC", "*.M4A", "*.AAC"];

    /// <inheritdoc />
    public Task<IReadOnlyList<string>?> PromptAsync(string title, params InputField[] fields) =>
        new InputDialog(title, fields).ShowDialog<IReadOnlyList<string>?>(Owner);

    /// <inheritdoc />
    public Task<NewEventChoice?> AskNewEventAsync(IReadOnlyList<string> halls) =>
        new NewEventDialog(halls).ShowDialog<NewEventChoice?>(Owner);

    /// <inheritdoc />
    public Task ShowSoundCheckAsync(SoundCheckViewModel check) => new SoundCheckDialog(check).ShowDialog(Owner);

    /// <inheritdoc />
    public void ShowSequence(SequenceViewModel sequence) => SequenceWindow.Show(owner, sequence);

    /// <inheritdoc />
    public void ShowOutputs(ViewModels.Outputs.OutputsViewModel outputs) => OutputsWindow.Show(owner, outputs);

    /// <inheritdoc />
    public Task ShowShortcutsAsync(IReadOnlyList<ShortcutLine> lines) => new ShortcutsDialog(lines).ShowDialog(Owner);

    /// <inheritdoc />
    public Task<bool> EditTrackAsync(TrimEditorViewModel editor) => new TrimDialog(editor).ShowDialog<bool>(Owner);

    /// <inheritdoc />
    public Task ShowMessageAsync(string title, string message) =>
        new MessageDialog(title, message, MessageButtons.Ok).ShowDialog<DialogChoice>(Owner);

    /// <inheritdoc />
    public Task<DialogChoice> ConfirmAsync(string title, string message, bool allowCancel) =>
        new MessageDialog(title, message, allowCancel ? MessageButtons.YesNoCancel : MessageButtons.YesNo)
            .ShowDialog<DialogChoice>(Owner);

    /// <inheritdoc />
    public Task<int?> ChooseAsync(string title, string message, IReadOnlyList<string> options) =>
        new ChoiceDialog(title, message, options).ShowDialog<int?>(Owner);

    /// <inheritdoc />
    public async Task<string?> PickEventToOpenAsync()
    {
        var files = await Owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Localizer.Get("Cmd_Open"),
            AllowMultiple = false,
            FileTypeFilter = [EventFileType()],
        }).ConfigureAwait(true);
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    /// <inheritdoc />
    public async Task<string?> PickEventToSaveAsync(string suggestedName)
    {
        var file = await Owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Localizer.Get("Cmd_SaveAs"),
            SuggestedFileName = suggestedName,
            DefaultExtension = "cueroster",
            FileTypeChoices = [EventFileType()],
        }).ConfigureAwait(true);
        return file?.TryGetLocalPath();
    }

    /// <inheritdoc />
    public void OpenHallScreen(HallScreenViewModel screen)
    {
        // Not owned by the main window, so it can go full screen on another
        // display and stay there while the main window is minimised.
        var window = new HallScreenWindow { DataContext = screen };
        window.Closed += (_, _) => screen.Dispose();
        window.Show();
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<string>> PickAudioFilesAsync()
    {
        var files = await Owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Localizer.Get("Cmd_AddMusic"),
            AllowMultiple = true,
            FileTypeFilter = [new FilePickerFileType(Localizer.Get("File_TypeAudio")) { Patterns = AudioPatterns }],
        }).ConfigureAwait(true);
        return files.Select(f => f.TryGetLocalPath()).OfType<string>().ToList();
    }

    /// <inheritdoc />
    public async Task<string?> PickReportToSaveAsync(string suggestedName, bool allowCsv)
    {
        var pdf = new FilePickerFileType("PDF") { Patterns = ["*.pdf"] };
        var csv = new FilePickerFileType(Localizer.Get("File_TypeCsv")) { Patterns = ["*.csv"] };
        var file = await Owner.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = Localizer.Get("Cmd_Export"),
            SuggestedFileName = suggestedName,
            DefaultExtension = "pdf",
            FileTypeChoices = allowCsv ? [pdf, csv] : [pdf],
        }).ConfigureAwait(true);
        return file?.TryGetLocalPath();
    }

    /// <inheritdoc />
    public Task ShowAboutAsync() => new AboutDialog().ShowDialog(Owner);

    /// <inheritdoc />
    public Task ShowEventLookAsync(EventLookViewModel look) => new EventLookDialog(look).ShowDialog(Owner);

    /// <inheritdoc />
    public async Task<string?> PickLogoAsync()
    {
        var files = await Owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Localizer.Get("Look_ChooseLogo"),
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType(Localizer.Get("File_TypePicture"))
                {
                    Patterns = ["*.png", "*.jpg", "*.jpeg", "*.webp", "*.PNG", "*.JPG", "*.JPEG", "*.WEBP"],
                },
            ],
        }).ConfigureAwait(true);
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    /// <inheritdoc />
    public async Task<string?> PickSheetAsync()
    {
        var files = await Owner.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Localizer.Get("Cmd_ImportEntries"),
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType(Localizer.Get("File_TypeSheet")) { Patterns = ["*.csv", "*.xlsx", "*.CSV", "*.XLSX"] }],
        }).ConfigureAwait(true);
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    /// <inheritdoc />
    public async Task<string?> PickFolderAsync(string title)
    {
        var folders = await Owner.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
        }).ConfigureAwait(true);
        return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
    }

    /// <summary>The file type of CueRoster documents, for file pickers.</summary>
    /// <returns>The type.</returns>
    internal static FilePickerFileType EventFileType() =>
        new(Localizer.Get("File_TypeEvent")) { Patterns = ["*.cueroster"] };
}

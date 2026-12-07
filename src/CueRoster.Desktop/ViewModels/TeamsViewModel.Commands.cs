using CueRoster.Application.Music;
using CueRoster.Application.Playback;
using CueRoster.Application.Settings;
using CueRoster.Application.Teams;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// The Teams page's commands: register and edit teams, entries and tracks.
public sealed partial class TeamsViewModel
{
    /// <summary>Gets the command that registers a team.</summary>
    public RelayCommand AddTeamCommand { get; }

    /// <summary>Gets the command that edits the selected team.</summary>
    public RelayCommand EditTeamCommand { get; }

    /// <summary>Gets the command that removes the selected team.</summary>
    public RelayCommand RemoveTeamCommand { get; }

    /// <summary>Gets the command that adds an entry to the selected team.</summary>
    public RelayCommand AddEntryCommand { get; }

    /// <summary>Gets the command that edits the selected entry.</summary>
    public RelayCommand EditEntryCommand { get; }

    /// <summary>Gets the command that removes the selected entry.</summary>
    public RelayCommand RemoveEntryCommand { get; }

    /// <summary>Gets the command that imports music files as tracks of the selected entry.</summary>
    public RelayCommand AddTracksCommand { get; }

    /// <summary>Gets the command that renames or trims the selected track.</summary>
    public RelayCommand EditTrackCommand { get; }

    /// <summary>Gets the command that removes the selected track.</summary>
    public RelayCommand RemoveTrackCommand { get; }

    /// <summary>Gets the command that moves the selected track earlier.</summary>
    public RelayCommand MoveTrackUpCommand { get; }

    /// <summary>Gets the command that moves the selected track later.</summary>
    public RelayCommand MoveTrackDownCommand { get; }

    /// <summary>Gets the command that plays the selected track (to listen before the show).</summary>
    public RelayCommand PlayTrackCommand { get; }

    /// <summary>Gets the command that plays the selected track on the preview output (headphones).</summary>
    public RelayCommand PreviewTrackCommand { get; }

    /// <summary>Gets the command that plays the selected track in the warm-up area.</summary>
    public RelayCommand WarmUpTrackCommand { get; }

    private async Task AddTeamAsync()
    {
        var values = await PromptTeamAsync("Cmd_AddTeam", string.Empty, string.Empty).ConfigureAwait(true);
        if (values is not null)
        {
            var team = await Context.Send(new RegisterTeam(values[0], Optional(values[1]))).ConfigureAwait(true);
            await RevealAsync(team).ConfigureAwait(true);
        }
    }

    private async Task EditTeamAsync()
    {
        var team = _selectedTeam!.View;
        var values = await PromptTeamAsync("Cmd_Edit", team.Name, team.Club ?? string.Empty).ConfigureAwait(true);
        if (values is not null)
        {
            await Context.Send(new UpdateTeam(team.Team, values[0], Optional(values[1]))).ConfigureAwait(true);
        }
    }

    private async Task RemoveTeamAsync()
    {
        if (await ConfirmAsync("Confirm_RemoveTeam", _selectedTeam!.Name).ConfigureAwait(true))
        {
            await Context.Send(new RemoveTeam(_selectedTeam.View.Team)).ConfigureAwait(true);
        }
    }

    private async Task AddEntryAsync()
    {
        if (await PromptEntryAsync("Cmd_AddEntry", string.Empty, string.Empty, null).ConfigureAwait(true) is { } entry)
        {
            var team = _selectedTeam!.View.Team;
            var added = await Context.Send(new AddEntry(team, entry.Title, entry.Category, entry.Max)).ConfigureAwait(true);
            await RevealAsync(team, added).ConfigureAwait(true);
        }
    }

    private async Task EditEntryAsync()
    {
        var view = _selectedEntry!.View.Entry;
        if (await PromptEntryAsync("Cmd_Edit", view.Title, view.Category ?? string.Empty, view.MaxDuration)
                .ConfigureAwait(true) is { } entry)
        {
            await Context.Send(new UpdateEntry(view.Entry, entry.Title, entry.Category, entry.Max)).ConfigureAwait(true);
        }
    }

    private async Task RemoveEntryAsync()
    {
        if (await ConfirmAsync("Confirm_RemoveEntry", _selectedEntry!.Title).ConfigureAwait(true))
        {
            await Context.Send(new RemoveEntry(_selectedEntry.View.Entry.Entry)).ConfigureAwait(true);
        }
    }

    private Task AddTracksAsync() => AddMusicCoreAsync(_selectedEntry!.View.Entry.Entry, null);

    /// <summary>
    /// Adds music to an entry from anywhere (the program, the check page, a
    /// file dropped on a line), errors shown to the operator.
    /// </summary>
    /// <param name="entry">The entry.</param>
    /// <param name="paths">The files, or <see langword="null"/> to ask for them.</param>
    /// <returns>Whether it went without an error.</returns>
    public Task<bool> AddMusicAsync(Domain.EntryId entry, IReadOnlyList<string>? paths = null) =>
        Context.RunAsync(() => AddMusicCoreAsync(entry, paths));

    private async Task AddMusicCoreAsync(Domain.EntryId entry, IReadOnlyList<string>? paths)
    {
        var added = new List<Domain.TrackId>();
        foreach (var path in paths ?? await Context.Ui.PickAudioFilesAsync().ConfigureAwait(true))
        {
            // Import copies the file into this computer's media store and
            // reads its length; the track is then attached by content hash.
            var asset = await Context.Send(new ImportAudio(path)).ConfigureAwait(true);
            added.Add(await Context.Send(new AttachTrack(entry, Path.GetFileNameWithoutExtension(path), asset, null))
                .ConfigureAwait(true));
        }

        if (added.Count > 0 && _teams.FirstOrDefault(t => t.Entries.Any(e => e.Entry.Entry == entry)) is { } team)
        {
            await RevealAsync(team.Team, entry, added[0]).ConfigureAwait(true);
        }

        await CheckAddedMusicAsync(entry, added).ConfigureAwait(true);
    }

    /// <summary>Selects an entry, with its team, for the Teams page.</summary>
    /// <param name="entry">The entry.</param>
    /// <returns>A task that completes when it is shown.</returns>
    public async Task ShowEntryAsync(Domain.EntryId entry)
    {
        await RefreshAsync(_hasEvent).ConfigureAwait(true);
        if (_teams.FirstOrDefault(t => t.Entries.Any(e => e.Entry.Entry == entry)) is { } team)
        {
            await RevealAsync(team.Team, entry).ConfigureAwait(true);
        }
    }

    private async Task EditTrackAsync()
    {
        var entry = _selectedEntry!.View.Entry.Entry;
        var track = _selectedTrack!.View;
        var editor = new TrimEditorViewModel(Context, entry, track);
        if (!await Context.Ui.EditTrackAsync(editor).ConfigureAwait(true))
        {
            return;
        }

        if (editor.Title != track.Title && !string.IsNullOrWhiteSpace(editor.Title))
        {
            await Context.Send(new RenameTrack(entry, track.Track, editor.Title.Trim())).ConfigureAwait(true);
        }

        await Context.Send(new TrimTrack(entry, track.Track, editor.StartTime, editor.EndToSave)).ConfigureAwait(true);
    }

    private async Task RemoveTrackAsync()
    {
        if (await ConfirmAsync("Confirm_RemoveTrack", _selectedTrack!.Title).ConfigureAwait(true))
        {
            await Context.Send(new RemoveTrack(_selectedEntry!.View.Entry.Entry, _selectedTrack.View.Track))
                .ConfigureAwait(true);
        }
    }

    private async Task MoveTrackAsync(int delta) =>
        await Context.Send(new MoveTrack(_selectedEntry!.View.Entry.Entry, _selectedTrack!.View.Track, TrackIndex + delta))
            .ConfigureAwait(true);

    private async Task WarmUpTrackAsync() =>
        await Context.Send(new PlayWarmUp(_selectedEntry!.View.Entry.Entry, _selectedTrack!.View.Track)).ConfigureAwait(true);

    private async Task PreviewTrackAsync() =>
        await Context.Send(new PreviewTrack(_selectedEntry!.View.Entry.Entry, _selectedTrack!.View.Track)).ConfigureAwait(true);

    private async Task PlayTrackAsync() =>
        await Context.Send(new PlayTrack(_selectedEntry!.View.Entry.Entry, _selectedTrack!.View.Track)).ConfigureAwait(true);

    private async Task<IReadOnlyList<string>?> PromptTeamAsync(string titleKey, string name, string club)
    {
        // Teams already in the event are not offered: the same team twice is a mistake, not a shortcut.
        var remembered = await Context.Query(new GetRememberedNames()).ConfigureAwait(true);
        return await Context.Ui.PromptAsync(
            Localizer.Get(titleKey),
            new InputField(Localizer.Get("Field_Name"), name)
            {
                Completions = NameSuggestions.Combine([], remembered.Teams, _teams.Select(t => t.Name)),
            },
            new InputField(Localizer.Get("Field_Club"), club)
            {
                Completions = NameSuggestions.Combine(_teams.Select(t => t.Club), remembered.Clubs),
            }).ConfigureAwait(true);
    }

    private async Task<(string Title, string? Category, TimeSpan? Max)?> PromptEntryAsync(
        string titleKey, string title, string category, TimeSpan? max)
    {
        var remembered = await Context.Query(new GetRememberedNames()).ConfigureAwait(true);
        var values = await Context.Ui.PromptAsync(
            Localizer.Get(titleKey),
            new InputField(Localizer.Get("Field_Title"), title),
            new InputField(Localizer.Get("Field_Category"), category)
            {
                Suggestions = NameSuggestions.Combine(UsedCategories(), remembered.Categories),
            },
            new InputField(Localizer.Get("Field_MaxTime"), TimeText.Format(max), "m:ss")).ConfigureAwait(true);
        if (values is null)
        {
            return null;
        }

        if (!TimeText.TryParse(values[2], out var parsed))
        {
            await ShowInvalidTimeAsync().ConfigureAwait(true);
            return null;
        }

        return (values[0], Optional(values[1]), parsed);
    }

    /// <summary>The classes already given to entries, so the same class is spelt the same way every time.</summary>
    private List<string> UsedCategories() =>
        [.. _teams.SelectMany(t => t.Entries).Select(e => e.Entry.Category).OfType<string>()
            .Distinct(StringComparer.CurrentCultureIgnoreCase).Order(StringComparer.CurrentCultureIgnoreCase)];

    private async Task<bool> ConfirmAsync(string key, string name) =>
        await Context.Ui.ConfirmAsync(Localizer.Get("Cmd_Remove"), Localizer.Format(key, name), allowCancel: false)
            .ConfigureAwait(true) == DialogChoice.Yes;

    private Task ShowInvalidTimeAsync() =>
        Context.Ui.ShowMessageAsync(Localizer.Get("Error_Title"), Localizer.Get("Error_InvalidTime"));

    private static string? Optional(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

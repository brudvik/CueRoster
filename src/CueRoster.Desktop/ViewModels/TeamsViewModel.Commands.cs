using CueRoster.Application.Music;
using CueRoster.Application.Playback;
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

    private async Task AddTeamAsync()
    {
        var values = await PromptTeamAsync("Cmd_AddTeam", string.Empty, string.Empty).ConfigureAwait(true);
        if (values is not null)
        {
            await Context.Send(new RegisterTeam(values[0], Optional(values[1]))).ConfigureAwait(true);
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
            await Context.Send(new AddEntry(_selectedTeam!.View.Team, entry.Title, entry.Category, entry.Max))
                .ConfigureAwait(true);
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

    private async Task AddTracksAsync()
    {
        var entry = _selectedEntry!.View.Entry.Entry;
        var added = new List<Domain.TrackId>();
        foreach (var path in await Context.Ui.PickAudioFilesAsync().ConfigureAwait(true))
        {
            // Import copies the file into this computer's media store and
            // reads its length; the track is then attached by content hash.
            var asset = await Context.Send(new ImportAudio(path)).ConfigureAwait(true);
            added.Add(await Context.Send(new AttachTrack(entry, Path.GetFileNameWithoutExtension(path), asset, null))
                .ConfigureAwait(true));
        }

        await CheckAddedMusicAsync(entry, added).ConfigureAwait(true);
    }

    private async Task EditTrackAsync()
    {
        var entry = _selectedEntry!.View.Entry.Entry;
        var track = _selectedTrack!.View;
        var values = await Context.Ui.PromptAsync(
            Localizer.Get("Cmd_Edit"),
            new InputField(Localizer.Get("Field_Title"), track.Title),
            new InputField(Localizer.Get("Field_Start"), TimeText.Format(track.Start), "m:ss"),
            new InputField(Localizer.Get("Field_End"), TimeText.Format(track.Start + track.Duration), "m:ss"))
            .ConfigureAwait(true);
        if (values is null)
        {
            return;
        }

        if (!TimeText.TryParse(values[1], out var start) || !TimeText.TryParse(values[2], out var end))
        {
            await ShowInvalidTimeAsync().ConfigureAwait(true);
            return;
        }

        if (values[0] != track.Title)
        {
            await Context.Send(new RenameTrack(entry, track.Track, values[0])).ConfigureAwait(true);
        }

        await Context.Send(new TrimTrack(entry, track.Track, start ?? TimeSpan.Zero, end)).ConfigureAwait(true);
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

    private async Task PreviewTrackAsync() =>
        await Context.Send(new PreviewTrack(_selectedEntry!.View.Entry.Entry, _selectedTrack!.View.Track)).ConfigureAwait(true);

    private async Task PlayTrackAsync() =>
        await Context.Send(new PlayTrack(_selectedEntry!.View.Entry.Entry, _selectedTrack!.View.Track)).ConfigureAwait(true);

    private Task<IReadOnlyList<string>?> PromptTeamAsync(string titleKey, string name, string club) =>
        Context.Ui.PromptAsync(
            Localizer.Get(titleKey),
            new InputField(Localizer.Get("Field_Name"), name),
            new InputField(Localizer.Get("Field_Club"), club));

    private async Task<(string Title, string? Category, TimeSpan? Max)?> PromptEntryAsync(
        string titleKey, string title, string category, TimeSpan? max)
    {
        var values = await Context.Ui.PromptAsync(
            Localizer.Get(titleKey),
            new InputField(Localizer.Get("Field_Title"), title),
            new InputField(Localizer.Get("Field_Category"), category),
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

    private async Task<bool> ConfirmAsync(string key, string name) =>
        await Context.Ui.ConfirmAsync(Localizer.Get("Cmd_Remove"), Localizer.Format(key, name), allowCancel: false)
            .ConfigureAwait(true) == DialogChoice.Yes;

    private Task ShowInvalidTimeAsync() =>
        Context.Ui.ShowMessageAsync(Localizer.Get("Error_Title"), Localizer.Get("Error_InvalidTime"));

    private static string? Optional(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

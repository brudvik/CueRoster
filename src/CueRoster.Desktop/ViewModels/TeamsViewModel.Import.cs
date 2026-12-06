using CueRoster.Application.Import;
using CueRoster.Application.Music;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// Importing a registration list (.csv or .xlsx) with its music.
public sealed partial class TeamsViewModel
{
    // Formats CueRoster plays; others in the music folder are ignored.
    private static readonly string[] MusicExtensions = [".mp3", ".wav", ".flac", ".m4a", ".aac"];

    /// <summary>Gets the command that imports teams and entries from a registration list.</summary>
    public RelayCommand ImportEntriesCommand { get; }

    /// <summary>
    /// Reads the list, optionally finds the music in a folder, shows what was
    /// found and asks before changing anything; then imports the music and
    /// adds everything as one change.
    /// </summary>
    private async Task ImportEntriesAsync()
    {
        var path = await Context.Ui.PickSheetAsync().ConfigureAwait(true);
        if (path is null)
        {
            return;
        }

        var sheet = await Context.Query(new ReadEntrySheet(path)).ConfigureAwait(true);
        if (sheet.Rows.Count == 0)
        {
            await Context.Ui.ShowMessageAsync(Localizer.Get("Cmd_ImportEntries"), Localizer.Get("Import_NoRows")).ConfigureAwait(true);
            return;
        }

        var folder = await Context.Ui.PickFolderAsync(Localizer.Get("Import_MusicFolder")).ConfigureAwait(true);
        var files = folder is null
            ? []
            : Directory.EnumerateFiles(folder)
                .Where(f => MusicExtensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                .ToList();
        var matches = MusicMatcher.Match(sheet.Rows, files);

        var teams = sheet.Rows.Select(r => r.Team.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var question = Localizer.Format(
            "Import_Confirm", sheet.Rows.Count, teams, matches.Count(m => m is not null), sheet.Skipped.Count);
        if (await Context.Ui.ConfirmAsync(Localizer.Get("Cmd_ImportEntries"), question, allowCancel: false)
                .ConfigureAwait(true) != DialogChoice.Yes)
        {
            return;
        }

        // Import each file once, even when two entries share it.
        var imported = new Dictionary<string, Domain.Music.AudioAsset>(StringComparer.OrdinalIgnoreCase);
        var entries = new List<EntryToImport>();
        for (var i = 0; i < sheet.Rows.Count; i++)
        {
            Domain.Music.AudioAsset? music = null;
            if (matches[i] is { } file)
            {
                if (!imported.TryGetValue(file, out music))
                {
                    music = await Context.Send(new ImportAudio(file)).ConfigureAwait(true);
                    imported[file] = music;
                }
            }

            entries.Add(new EntryToImport(sheet.Rows[i], music));
        }

        var summary = await Context.Send(new ImportEntries(entries)).ConfigureAwait(true);
        await Context.Ui.ShowMessageAsync(
            Localizer.Get("Cmd_ImportEntries"),
            Localizer.Format("Import_Done", summary.TeamsAdded, summary.EntriesAdded, summary.TracksAdded, summary.EntriesSkipped))
            .ConfigureAwait(true);
    }
}

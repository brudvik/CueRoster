using CueRoster.Application.Import;
using CueRoster.Application.Music;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// Importing a registration list (.csv or .xlsx) with its music.
public sealed partial class TeamsViewModel
{
    // The entries without music named after an import; the rest are counted.
    private const int MaxMissingShown = 12;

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

        // Import each file once, even when two entries share it. The entries
        // go into the programs at once, in start-number or list order.
        var (zones, fallback) = await ImportZonesAsync().ConfigureAwait(true);
        var imported = new Dictionary<string, Domain.Music.AudioAsset>(StringComparer.OrdinalIgnoreCase);
        var entries = new List<EntryToImport>();
        foreach (var (i, zone) in ImportPlanner.Plan(sheet.Rows, zones, fallback))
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

            entries.Add(new EntryToImport(sheet.Rows[i], music, zone));
        }

        var summary = await Context.Send(new ImportEntries(entries)).ConfigureAwait(true);
        await Context.Ui.ShowMessageAsync(Localizer.Get("Cmd_ImportEntries"), await ImportReportAsync(summary).ConfigureAwait(true))
            .ConfigureAwait(true);
    }

    /// <summary>The zones entries can go to, and the one for rows that name none: the zone this computer plays, or the first.</summary>
    private async Task<(List<ImportZone> Zones, Domain.ZoneId? Fallback)> ImportZonesAsync()
    {
        var overview = await Context.Query(new GetEventOverview()).ConfigureAwait(true);
        var zones = overview.Halls.SelectMany(h => h.Zones).Select(z => new ImportZone(z.Zone, z.Name)).ToList();
        var playing = (await Context.Query(new GetPlaybackStatus()).ConfigureAwait(true)).Zone;
        return (zones, zones.Exists(z => z.Zone == playing) ? playing : zones.FirstOrDefault()?.Zone);
    }

    /// <summary>What the import did, and which entries still need music, so nothing is forgotten before the show.</summary>
    private async Task<string> ImportReportAsync(ImportSummary summary)
    {
        var report = Localizer.Format("Import_Done", summary.TeamsAdded, summary.EntriesAdded, summary.TracksAdded, summary.EntriesSkipped);
        if (summary.EntriesScheduled > 0)
        {
            report += Environment.NewLine + Localizer.Count("Import_Scheduled", summary.EntriesScheduled);
        }

        var missing = (await Context.Query(new GetValidationIssues()).ConfigureAwait(true))
            .Where(i => i.Kind == ValidationIssueKind.EntryWithoutTracks).Select(i => i.Subject).ToList();
        if (missing.Count > 0)
        {
            // A long list would push the OK button off the screen.
            var shown = string.Join(Environment.NewLine, missing.Take(MaxMissingShown).Select(s => $"• {s}"));
            var more = missing.Count > MaxMissingShown ? Environment.NewLine + Localizer.Format("Import_MissingMore", missing.Count - MaxMissingShown) : string.Empty;
            report += Environment.NewLine + Environment.NewLine + Localizer.Format("Import_Missing", shown + more);
        }

        return report;
    }
}

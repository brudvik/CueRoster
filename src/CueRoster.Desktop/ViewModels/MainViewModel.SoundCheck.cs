using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// The sound check of the zone on the program page (or the one this computer plays).
public sealed partial class MainViewModel
{
    private RelayCommand? _soundCheckCommand;

    /// <summary>Gets the command that opens the sound check of the zone shown.</summary>
    public RelayCommand SoundCheckCommand => _soundCheckCommand ??= new RelayCommand(
        () => _context.RunAsync(OpenSoundCheckAsync), () => HasEvent);

    private async Task OpenSoundCheckAsync()
    {
        var zone = Program.Zone ?? (await _context.Query(new GetPlaybackStatus()).ConfigureAwait(true)).Zone;
        if (zone is not { } chosen)
        {
            await _context.Ui.ShowMessageAsync(Localizer.Get("SoundCheck_Title"), Localizer.Get("SoundCheck_NoZone")).ConfigureAwait(true);
            return;
        }

        var runOrder = await _context.Query(new GetRunOrder(chosen)).ConfigureAwait(true);
        using var check = new SoundCheckViewModel(_context, $"{runOrder.HallName} · {runOrder.ZoneName}", SoundCheck.Build(runOrder, SoundCheck.DefaultSnippet));
        await _context.Ui.ShowSoundCheckAsync(check).ConfigureAwait(true);

        // Marked tracks are listed once more, so they are not forgotten when the window closes.
        if (check.Flagged is { Count: > 0 } flagged)
        {
            var lines = string.Join(Environment.NewLine, flagged.Select(r => $"{r.Item.Number}. {r.Item.Team} – {r.Item.Title}"));
            await _context.Ui.ShowMessageAsync(Localizer.Get("SoundCheck_Title"), Localizer.Format("SoundCheck_FlaggedSummary", lines)).ConfigureAwait(true);
        }
    }
}

using CueRoster.Application.Persistence;
using CueRoster.Application.Queries;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// Saving a zone package: one zone's program and music, for the computer that
// runs it; and bringing its change log back afterwards.
public sealed partial class MainViewModel
{
    /// <summary>Gets the command that saves a zone package.</summary>
    public RelayCommand SaveZonePackageCommand { get; private set; } = null!;

    /// <summary>Gets the command that brings a returned zone package's change log into the open event.</summary>
    public RelayCommand MergeZonePackageCommand { get; private set; } = null!;

    private async Task MergeZonePackageAsync()
    {
        if (await _context.Ui.PickEventToOpenAsync().ConfigureAwait(true) is not { } path)
        {
            return;
        }

        var result = await _context.Send(new MergeZonePackage(path)).ConfigureAwait(true);
        IsBackstageOpen = false;
        var zone = result.Zone ?? Path.GetFileNameWithoutExtension(path);
        var message = result.Added == 0
            ? Localizer.Format("ZonePackage_NothingNew", zone)
            : Localizer.Format("ZonePackage_Merged", result.Added, zone);
        await _context.Ui.ShowMessageAsync(Localizer.Get("Cmd_MergeZonePackage"), message).ConfigureAwait(true);
    }

    /// <summary>
    /// Asks which zone (the one shown is suggested first) and where, then
    /// saves the package. The open event stays as it is.
    /// </summary>
    private async Task SaveZonePackageAsync()
    {
        var overview = await _context.Query(new GetEventOverview()).ConfigureAwait(true);
        var zones = overview.Halls
            .SelectMany(h => h.Zones.Select(z => (z.Zone, HallName: h.Name, ZoneName: z.Name)))
            .ToList();
        if (zones.Count == 0)
        {
            await _context.Ui.ShowMessageAsync(Localizer.Get("Cmd_SaveZonePackage"), Localizer.Get("Nav_NoHalls"))
                .ConfigureAwait(true);
            return;
        }

        // Put the zone on screen first, so the usual answer is just OK.
        var shown = Navigation.SelectedZone;
        zones = [.. zones.OrderBy(z => z.Zone == shown ? 0 : 1)];
        var choice = await _context.Ui.ChooseAsync(
            Localizer.Get("Cmd_SaveZonePackage"), Localizer.Get("ZonePackage_Choose"),
            zones.Select(z => $"{z.HallName} · {z.ZoneName}").ToList()).ConfigureAwait(true);
        if (choice is not { } index)
        {
            return;
        }

        var (zone, _, zoneName) = zones[index];
        var path = await _context.Ui.PickEventToSaveAsync($"{_document.Name} - {zoneName}").ConfigureAwait(true);
        if (path is null)
        {
            return;
        }

        var result = await _context.Send(new SaveZonePackage(zone, path)).ConfigureAwait(true);
        IsBackstageOpen = false;
        var message = Localizer.Format("ZonePackage_Saved", zoneName) + Environment.NewLine
            + Localizer.Format("File_Size", SizeText.Format(result.Size));
        if (result.MissingAudio.Count > 0)
        {
            message += Environment.NewLine + Localizer.Format("File_MissingAudio", result.MissingAudio.Count);
        }

        await _context.Ui.ShowMessageAsync(Localizer.Get("Cmd_SaveZonePackage"), message).ConfigureAwait(true);
    }
}

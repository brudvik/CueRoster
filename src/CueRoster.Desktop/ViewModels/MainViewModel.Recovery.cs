using System.Globalization;
using Avalonia.Threading;
using CueRoster.Application.Persistence;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;

namespace CueRoster.Desktop.ViewModels;

// Autosave and recovery after a crash.
public sealed partial class MainViewModel
{
    /// <summary>How often unsaved changes are copied to a recovery point.</summary>
    private static readonly TimeSpan AutosaveInterval = TimeSpan.FromSeconds(20);

    private DispatcherTimer? _autosave;

    /// <summary>
    /// Keeps a recovery point of unsaved changes every few seconds. The timer
    /// runs on the UI thread, where changes are made, so the snapshot is
    /// never taken in the middle of one.
    /// </summary>
    private void StartAutosave()
    {
        _autosave = new DispatcherTimer { Interval = AutosaveInterval };
        _autosave.Tick += async (_, _) => await _context.RunAsync(() => _context.Send(new SaveRecoveryPoint())).ConfigureAwait(true);
        _autosave.Start();
    }

    /// <summary>
    /// At start, offers to recover events left behind by a crash, newest
    /// first. One is opened at most; the others are offered again, or thrown
    /// away when the user says no.
    /// </summary>
    /// <returns>Whether an event was recovered (and so is now open).</returns>
    private async Task<bool> OfferRecoveryAsync()
    {
        var points = await _context.Query(new GetRecoveryPoints()).ConfigureAwait(true);
        foreach (var point in points)
        {
            var when = point.SavedAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
            var choice = await _context.Ui.ConfirmAsync(
                Localizer.Get("Recovery_Title"), Localizer.Format("Recovery_Question", point.Event.Name, when), allowCancel: true)
                .ConfigureAwait(true);
            var id = new EventId(point.Event.Id);
            if (choice == DialogChoice.Yes)
            {
                return await _context.RunAsync(() => _context.Send(new RecoverEvent(id))).ConfigureAwait(true);
            }

            if (choice == DialogChoice.No)
            {
                await _context.RunAsync(() => _context.Send(new DiscardRecovery(id))).ConfigureAwait(true);
            }
        }

        return false;
    }

    /// <summary>
    /// After a deliberate exit (saved, or "don't save" chosen), the recovery
    /// point is not needed: only a crash should leave one behind.
    /// </summary>
    /// <returns>A task that completes when it is removed.</returns>
    public async Task ForgetRecoveryAsync()
    {
        _autosave?.Stop();
        if (_document.Event is { } evt)
        {
            await _context.RunAsync(() => _context.Send(new DiscardRecovery(evt))).ConfigureAwait(true);
        }
    }
}

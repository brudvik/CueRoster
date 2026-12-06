using CueRoster.Application.Queries;
using CueRoster.Application.Teams;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;

namespace CueRoster.Desktop.ViewModels;

// Checking music as it is added: silence at the start or end is offered for
// trimming at once, and an entry that is now over its maximum time is told.
public sealed partial class TeamsViewModel
{
    private async Task CheckAddedMusicAsync(EntryId entry, List<TrackId> added)
    {
        if (added.Count == 0)
        {
            return;
        }

        var issues = await Context.Query(new GetValidationIssues()).ConfigureAwait(true);
        var silent = issues.Where(i => i.Kind == ValidationIssueKind.TrackWithSilence && i.Track is { } t && added.Contains(t)).ToList();
        if (silent.Count > 0)
        {
            var lines = string.Join("\n", silent.Select(i => $"• {i.Subject}: {CheckIssueViewModel.Describe(i)}"));
            var choice = await Context.Ui.ConfirmAsync(
                Localizer.Get("Cmd_AddMusic"), Localizer.Format("Check_TrimAsk", lines), allowCancel: false).ConfigureAwait(true);
            if (choice == DialogChoice.Yes)
            {
                foreach (var issue in silent)
                {
                    await Context.Send(new TrimSilence(entry, issue.Track!.Value)).ConfigureAwait(true);
                }

                issues = await Context.Query(new GetValidationIssues()).ConfigureAwait(true);
            }
        }

        if (issues.FirstOrDefault(i => i.Kind == ValidationIssueKind.EntryOverMaxDuration && i.Entry == entry) is { } over)
        {
            await Context.Ui.ShowMessageAsync(Localizer.Get("Cmd_AddMusic"),
                Localizer.Format("Check_OverMaxAfterAdd", TimeText.Format(over.Overrun))).ConfigureAwait(true);
        }
    }
}

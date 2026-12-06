using CueRoster.Application.Queries;
using CueRoster.Application.Teams;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;

namespace CueRoster.Desktop.ViewModels;

// Checking music as it is added: silence at the start or end is offered for
// trimming at once, an entry that is now over its maximum time is told, and
// an entry that now has several tracks is asked how they run.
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

        await AskPlayThroughAsync(entry).ConfigureAwait(true);
    }

    /// <summary>
    /// An entry with several tracks and no sequence needs a GO for every
    /// track, so the music stops after the first while the team performs on.
    /// A first-time operator rarely expects that, so ask once, when the second
    /// track arrives; playing through (a straight sequence) is the default.
    /// </summary>
    private async Task AskPlayThroughAsync(EntryId entry)
    {
        var teams = await Context.Query(new GetTeams()).ConfigureAwait(true);
        var view = teams.SelectMany(t => t.Entries).Select(e => e.Entry).FirstOrDefault(e => e.Entry == entry);
        if (view is not { Sequence: null, Tracks.Count: >= 2 })
        {
            return;
        }

        var choice = await Context.Ui.ConfirmAsync(
            Localizer.Get("PlayThrough_Title"), Localizer.Format("PlayThrough_Ask", view.TeamName, view.Tracks.Count), allowCancel: false)
            .ConfigureAwait(true);
        if (choice == DialogChoice.Yes)
        {
            await Context.Send(new SetSequence(entry, Domain.Teams.EntrySequence.Straight)).ConfigureAwait(true);
        }
    }
}

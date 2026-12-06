using CueRoster.Application.Scheduling;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// The speaker's text for an entry: what is said when the team is announced.
public sealed partial class TeamsViewModel
{
    /// <summary>Gets the command that edits the speaker's text of the selected entry.</summary>
    public RelayCommand SetAnnouncementCommand { get; }

    private async Task SetAnnouncementAsync()
    {
        var entry = _selectedEntry!.View.Entry;
        var values = await Context.Ui.PromptAsync(
            Localizer.Get("Cmd_Announcement"),
            new InputField(Localizer.Format("Field_Announcement", $"{entry.TeamName} – {entry.Title}"),
                entry.Announcement ?? string.Empty, Localizer.Get("Hint_Announcement"), Multiline: true))
            .ConfigureAwait(true);
        if (values is not null && values[0] != (entry.Announcement ?? string.Empty))
        {
            await Context.Send(new SetAnnouncement(entry.Entry, values[0])).ConfigureAwait(true);
        }
    }
}

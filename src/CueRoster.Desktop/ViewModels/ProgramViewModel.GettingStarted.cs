using CueRoster.Application.Queries;
using CueRoster.Application.Scheduling;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

// The first steps, shown on an empty program instead of a bare "empty" note:
// teams, music, the program and a sound check, each marked done when it is,
// with a button for the next thing to do. A first-time operator should never
// have to guess where to start.
public sealed partial class ProgramViewModel
{
    private int _teamCount;
    private int _entryCount;
    private int _withoutMusic;

    /// <summary>Gets the command that adds every entry not yet in a program to this zone, in the listed order.</summary>
    public RelayCommand ScheduleAllCommand { get; }

    /// <summary>Gets whether at least one team is entered.</summary>
    public bool IsTeamsStepDone => _teamCount > 0;

    /// <summary>Gets whether every entry has its music.</summary>
    public bool IsMusicStepDone => _entryCount > 0 && _withoutMusic == 0;

    /// <summary>Gets the text of the teams step, such as "12 teams entered".</summary>
    public string TeamsStepText => IsTeamsStepDone
        ? Localizer.Count("Start_TeamsDone", _teamCount)
        : Localizer.Get("Start_TeamsText");

    /// <summary>Gets the text of the music step, such as "3 entries have no music yet".</summary>
    public string MusicStepText => _entryCount == 0
        ? Localizer.Get("Start_MusicText")
        : _withoutMusic > 0 ? Localizer.Count("Start_MusicMissing", _withoutMusic) : Localizer.Get("Start_MusicDone");

    /// <summary>Gets the text of the program step: how to fill the program.</summary>
    public string ProgramStepText => Unscheduled.Count > 0
        ? Localizer.Count("Start_ProgramText", Unscheduled.Count)
        : Localizer.Get("Start_ProgramNoEntries");

    private async Task LoadProgressAsync()
    {
        var overview = await Context.Query(new GetEventOverview()).ConfigureAwait(true);
        var issues = await Context.Query(new GetValidationIssues()).ConfigureAwait(true);
        _teamCount = overview.TeamCount;
        _entryCount = overview.EntryCount;
        _withoutMusic = issues.Count(i => i.Kind == ValidationIssueKind.EntryWithoutTracks);
        foreach (var name in new[]
                 {
                     nameof(IsTeamsStepDone), nameof(IsMusicStepDone), nameof(TeamsStepText), nameof(MusicStepText), nameof(ProgramStepText),
                 })
        {
            OnPropertyChanged(name);
        }
    }

    private async Task ScheduleAllAsync()
    {
        // The list is in the order teams were entered (an imported list keeps
        // its order), which is the order most programs start from.
        var zone = _zone!.Value;
        foreach (var entry in Unscheduled.ToList())
        {
            await Context.Send(new ScheduleEntry(zone, entry.Entry, null)).ConfigureAwait(true);
        }
    }
}

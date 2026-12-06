using System.Collections.ObjectModel;
using CueRoster.Application.Queries;
using CueRoster.Application.Teams;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;

namespace CueRoster.Desktop.ViewModels;

/// <summary>One problem on the check page.</summary>
public sealed class CheckIssueViewModel
{
    /// <summary>Creates the line.</summary>
    /// <param name="issue">The problem found.</param>
    /// <param name="trim">Trims the silence of the issue's track; <see langword="null"/> when the issue is not about silence.</param>
    public CheckIssueViewModel(ValidationIssue issue, Func<Task>? trim)
    {
        ArgumentNullException.ThrowIfNull(issue);
        Subject = issue.Subject;
        Text = Describe(issue);
        IsMusic = issue.Kind is ValidationIssueKind.TrackWithSilence or ValidationIssueKind.EntryOverMaxDuration
            or ValidationIssueKind.EntryWithoutTracks;
        IsUnscheduled = issue.Kind == ValidationIssueKind.EntryNotScheduled;
        IsEmptyZone = issue.Kind == ValidationIssueKind.ZoneWithoutEntries;
        TrimCommand = trim is null ? null : new RelayCommand(trim);
    }

    /// <summary>Gets what the problem concerns, such as "Fjordbyen Drill – Åpning".</summary>
    public string Subject { get; }

    /// <summary>Gets the problem in words.</summary>
    public string Text { get; }

    /// <summary>Gets whether the problem is about music (shown with a music icon).</summary>
    public bool IsMusic { get; }

    /// <summary>Gets whether the issue is an entry in no program.</summary>
    public bool IsUnscheduled { get; }

    /// <summary>Gets whether the issue is a zone with an empty program.</summary>
    public bool IsEmptyZone { get; }

    /// <summary>Gets whether the issue is of another kind (shown with a warning sign).</summary>
    public bool IsOther => !IsMusic && !IsUnscheduled && !IsEmptyZone;

    /// <summary>Gets the command that trims the silence, or <see langword="null"/>.</summary>
    public RelayCommand? TrimCommand { get; }

    /// <summary>Gets whether the silence can be trimmed from here.</summary>
    public bool CanTrim => TrimCommand is not null;

    /// <summary>Describes a problem; also used when music has just been added.</summary>
    /// <param name="issue">The problem.</param>
    /// <returns>The translated text.</returns>
    public static string Describe(ValidationIssue issue)
    {
        ArgumentNullException.ThrowIfNull(issue);
        return issue.Kind switch
        {
            ValidationIssueKind.EntryWithoutTracks => Localizer.Get("Check_NoMusic"),
            ValidationIssueKind.EntryOverMaxDuration => Localizer.Format("Check_OverMax", TimeText.Format(issue.Overrun)),
            ValidationIssueKind.EntryNotScheduled => Localizer.Get("Check_NotScheduled"),
            ValidationIssueKind.ZoneWithoutEntries => Localizer.Get("Check_EmptyZone"),
            ValidationIssueKind.TrackWithSilence => Localizer.Format("Check_Silence",
                Seconds(issue.Silence?.Start ?? TimeSpan.Zero), Seconds(issue.Silence?.End ?? TimeSpan.Zero)),
            _ => issue.Kind.ToString(),
        };
    }

    private static string Seconds(TimeSpan time) => time.TotalSeconds.ToString("0.0", Localizer.Culture);
}

/// <summary>
/// The check page: what to fix before the show. Entries without music or
/// over their maximum time, entries not in a program, empty zones, and music
/// with silence at the start or end, which can be trimmed with one click.
/// </summary>
/// <param name="context">Dispatcher and dialogs.</param>
public sealed class CheckViewModel(UiContext context) : PageViewModel(context)
{
    private RelayCommand? _trimAll;
    private List<(EntryId Entry, TrackId Track)> _silent = [];

    /// <summary>Gets the problems found.</summary>
    public ObservableCollection<CheckIssueViewModel> Issues { get; } = [];

    /// <summary>Gets whether nothing was found.</summary>
    public bool IsClean => Issues.Count == 0;

    /// <summary>Gets the command that trims the silence of every track that has it.</summary>
    public RelayCommand TrimAllCommand => _trimAll ??= Command(TrimAllAsync, () => _silent.Count > 0);

    /// <inheritdoc />
    public override async Task RefreshAsync(bool hasEvent)
    {
        Issues.Clear();
        _silent = [];
        if (hasEvent)
        {
            foreach (var issue in await Context.Query(new GetValidationIssues()).ConfigureAwait(true))
            {
                Func<Task>? trim = issue is { Entry: { } entry, Track: { } track }
                    ? () => Context.RunAsync(() => Context.Send(new TrimSilence(entry, track)))
                    : null;
                if (trim is not null)
                {
                    _silent.Add((issue.Entry!.Value, issue.Track!.Value));
                }

                Issues.Add(new CheckIssueViewModel(issue, trim));
            }
        }

        OnPropertyChanged(nameof(IsClean));
        TrimAllCommand.RaiseCanExecuteChanged();
    }

    private async Task TrimAllAsync()
    {
        foreach (var (entry, track) in _silent.ToList())
        {
            await Context.Send(new TrimSilence(entry, track)).ConfigureAwait(true);
        }
    }
}

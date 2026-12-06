using System.Collections.ObjectModel;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Application.Scheduling;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;
using CueRoster.Domain.Scheduling;

namespace CueRoster.Desktop.ViewModels;

/// <summary>An entry not yet in any program, offered for scheduling.</summary>
/// <param name="Entry">The entry.</param>
/// <param name="Text">Team and entry title.</param>
/// <param name="DurationText">The entry's playing time.</param>
/// <param name="HasNoMusic">Whether it has no music yet (shown with a warning tile).</param>
public sealed record UnscheduledEntry(EntryId Entry, string Text, string DurationText, bool HasNoMusic = false)
{
    /// <summary>Gets whether it has music.</summary>
    public bool HasMusic => !HasNoMusic;
}

/// <summary>
/// The program page: the run order of one zone, like a page in a document,
/// with the entries not yet scheduled beside it. Planned times are in
/// <c>ProgramViewModel.Schedule.cs</c>.
/// </summary>
public sealed partial class ProgramViewModel : PageViewModel
{
    private ZoneId? _zone;
    private string _heading = string.Empty;
    private ProgramLineViewModel? _selectedLine;
    private UnscheduledEntry? _selectedUnscheduled;
    private PlaybackStatus? _lastStatus;

    /// <summary>Creates the page.</summary>
    /// <param name="context">Dispatcher and dialogs.</param>
    public ProgramViewModel(UiContext context)
        : base(context)
    {
        ScheduleCommand = Command(ScheduleAsync, () => _zone is not null && _selectedUnscheduled is not null);
        AddBreakCommand = Command(AddBreakAsync, () => _zone is not null);
        MoveUpCommand = Command(() => MoveAsync(-1), () => _selectedLine is not null && IndexOfSelected > 0);
        MoveDownCommand = Command(() => MoveAsync(+1), () => _selectedLine is not null && IndexOfSelected < Lines.Count - 1);
        RemoveCommand = Command(RemoveAsync, () => _selectedLine is not null);
        CueCommand = Command(CueAsync, () => _selectedLine is not null);
        CreateScheduleCommands();
    }

    /// <summary>Gets the lines of the program.</summary>
    public ObservableCollection<ProgramLineViewModel> Lines { get; } = [];

    /// <summary>Gets the entries not scheduled in any zone.</summary>
    public ObservableCollection<UnscheduledEntry> Unscheduled { get; } = [];

    /// <summary>Gets the zone shown, or <see langword="null"/> when none is chosen.</summary>
    public ZoneId? Zone => _zone;

    /// <summary>Gets whether a zone is shown.</summary>
    public bool HasZone => _zone is not null;

    /// <summary>Gets whether a zone is shown and its program is empty.</summary>
    public bool IsEmpty => _zone is not null && Lines.Count == 0;

    /// <summary>Gets the heading: hall and zone name.</summary>
    public string Heading
    {
        get => _heading;
        private set => SetProperty(ref _heading, value);
    }

    /// <summary>Gets or sets the selected line.</summary>
    public ProgramLineViewModel? SelectedLine
    {
        get => _selectedLine;
        set
        {
            if (SetProperty(ref _selectedLine, value))
            {
                RaiseCanExecute();
            }
        }
    }

    /// <summary>Gets or sets the selected unscheduled entry.</summary>
    public UnscheduledEntry? SelectedUnscheduled
    {
        get => _selectedUnscheduled;
        set
        {
            if (SetProperty(ref _selectedUnscheduled, value))
            {
                RaiseCanExecute();
            }
        }
    }

    /// <summary>Gets the command that adds the selected entry to the end of the program.</summary>
    public RelayCommand ScheduleCommand { get; }

    /// <summary>Gets the command that adds a break.</summary>
    public RelayCommand AddBreakCommand { get; }

    /// <summary>Gets the command that moves the selected line up.</summary>
    public RelayCommand MoveUpCommand { get; }

    /// <summary>Gets the command that moves the selected line down.</summary>
    public RelayCommand MoveDownCommand { get; }

    /// <summary>Gets the command that removes the selected line from the program.</summary>
    public RelayCommand RemoveCommand { get; }

    /// <summary>Gets the command that makes the selected line the next for GO.</summary>
    public RelayCommand CueCommand { get; }

    private int IndexOfSelected => _selectedLine is null ? -1 : Lines.IndexOf(_selectedLine);

    /// <summary>Shows the program of another zone.</summary>
    /// <param name="zone">The zone.</param>
    /// <returns>A task that completes when the program is loaded.</returns>
    public async Task ShowZoneAsync(ZoneId zone)
    {
        _zone = zone;
        OnPropertyChanged(nameof(Zone));
        OnPropertyChanged(nameof(HasZone));
        await RefreshAsync(true).ConfigureAwait(true);
    }

    /// <inheritdoc />
    public override async Task RefreshAsync(bool hasEvent)
    {
        var keep = _selectedLine?.Item;
        Lines.Clear();
        Unscheduled.Clear();
        if (!hasEvent)
        {
            _zone = null;
            Heading = string.Empty;
        }
        else
        {
            await LoadAsync().ConfigureAwait(true);
            await RefreshScheduleAsync().ConfigureAwait(true);
        }

        OnPropertyChanged(nameof(HasZone));
        OnPropertyChanged(nameof(IsEmpty));
        SelectedLine = Lines.FirstOrDefault(l => l.Item == keep);
        if (_lastStatus is not null)
        {
            ShowStatus(_lastStatus);
        }

        RaiseCanExecute();
    }

    /// <summary>Marks the line GO starts next and the line last started.</summary>
    /// <param name="status">The player's status.</param>
    public void ShowStatus(PlaybackStatus status)
    {
        ArgumentNullException.ThrowIfNull(status);
        _lastStatus = status;
        var sameZone = status.Zone == _zone;
        foreach (var line in Lines)
        {
            line.IsNext = sameZone && line.Item == status.NextItem;
            line.IsCurrent = sameZone && line.Item == status.CurrentItem;
            line.SetNextTrack(line.IsNext ? status.NextTrackIndex : -1);
        }
    }

    private async Task LoadAsync()
    {
        foreach (var team in await Context.Query(new GetTeams()).ConfigureAwait(true))
        {
            foreach (var entry in team.Entries.Where(e => e.ScheduledZone is null))
            {
                Unscheduled.Add(new UnscheduledEntry(
                    entry.Entry.Entry, $"{team.Name} – {entry.Entry.Title}", TimeText.Format(entry.Entry.TotalDuration),
                    entry.Entry.TotalDuration == TimeSpan.Zero));
            }
        }

        if (_zone is not { } zone)
        {
            Heading = string.Empty;
            return;
        }

        var view = await Context.Query(new GetRunOrder(zone)).ConfigureAwait(true);
        Heading = $"{view.HallName} · {view.ZoneName}";
        var number = 0;
        foreach (var line in view.Lines)
        {
            int? shown = line.Kind == ProgramItemKind.Entry ? ++number : null;
            Lines.Add(new ProgramLineViewModel(line, shown, PlayTrackAsync));
        }
    }

    private Task<bool> PlayTrackAsync(EntryId entry, TrackId track) =>
        Context.RunAsync(() => Context.Send(new PlayTrack(entry, track)));

    private async Task ScheduleAsync() =>
        await Context.Send(new ScheduleEntry(_zone!.Value, _selectedUnscheduled!.Entry, null)).ConfigureAwait(true);

    private async Task AddBreakAsync()
    {
        var values = await Context.Ui.PromptAsync(
            Localizer.Get("Cmd_AddBreak"),
            new InputField(Localizer.Get("Field_Label"), Localizer.Get("Program_BreakDefault"))).ConfigureAwait(true);
        if (values is not null)
        {
            // A break goes after the selected line, or at the end.
            int? index = _selectedLine is null ? null : IndexOfSelected + 1;
            await Context.Send(new AddBreak(_zone!.Value, values[0], index)).ConfigureAwait(true);
        }
    }

    private async Task MoveAsync(int delta) =>
        await Context.Send(new MoveProgramItem(_zone!.Value, _selectedLine!.Item, IndexOfSelected + delta))
            .ConfigureAwait(true);

    private async Task RemoveAsync() =>
        await Context.Send(new RemoveProgramItem(_zone!.Value, _selectedLine!.Item)).ConfigureAwait(true);

    private async Task CueAsync()
    {
        // GO plays the zone chosen in the playback panel; a line of another
        // zone cannot be cued, which protects a running show from browsing.
        if (!await Context.Send(new CueProgramItem(_selectedLine!.Item)).ConfigureAwait(true))
        {
            await Context.Ui.ShowMessageAsync(Localizer.Get("Cmd_Cue"), Localizer.Get("Program_CueOtherZone"))
                .ConfigureAwait(true);
        }
    }

    private void RaiseCanExecute()
    {
        foreach (var command in new[]
                 {
                     ScheduleCommand, AddBreakCommand, MoveUpCommand, MoveDownCommand, RemoveCommand, CueCommand,
                     SetScheduleCommand, SetBreakLengthCommand,
                 })
        {
            command.RaiseCanExecuteChanged();
        }
    }
}

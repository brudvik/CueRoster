using System.Collections.ObjectModel;
using CueRoster.Application.Queries;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

/// <summary>
/// The Teams page: teams, the selected team's entries and the selected
/// entry's tracks in three columns. Commands are in
/// <c>TeamsViewModel.Commands.cs</c>.
/// </summary>
public sealed partial class TeamsViewModel : PageViewModel
{
    private IReadOnlyList<TeamView> _teams = [];
    private TeamItem? _selectedTeam;
    private EntryItem? _selectedEntry;
    private TrackItem? _selectedTrack;
    private bool _hasEvent;

    /// <summary>Creates the page.</summary>
    /// <param name="context">Dispatcher and dialogs.</param>
    public TeamsViewModel(UiContext context)
        : base(context)
    {
        AddTeamCommand = Command(AddTeamAsync, () => _hasEvent);
        ImportEntriesCommand = Command(ImportEntriesAsync, () => _hasEvent);
        EditTeamCommand = Command(EditTeamAsync, () => _selectedTeam is not null);
        RemoveTeamCommand = Command(RemoveTeamAsync, () => _selectedTeam is not null);
        AddEntryCommand = Command(AddEntryAsync, () => _selectedTeam is not null);
        EditEntryCommand = Command(EditEntryAsync, () => _selectedEntry is not null);
        RemoveEntryCommand = Command(RemoveEntryAsync, () => _selectedEntry is not null);
        AddTracksCommand = Command(AddTracksAsync, () => _selectedEntry is not null);
        SetAnnouncementCommand = Command(SetAnnouncementAsync, () => _selectedEntry is not null);
        EditTrackCommand = Command(EditTrackAsync, () => _selectedTrack is not null);
        RemoveTrackCommand = Command(RemoveTrackAsync, () => _selectedTrack is not null);
        MoveTrackUpCommand = Command(() => MoveTrackAsync(-1), () => _selectedTrack is not null && TrackIndex > 0);
        MoveTrackDownCommand = Command(() => MoveTrackAsync(+1), () => _selectedTrack is not null && TrackIndex < Tracks.Count - 1);
        PlayTrackCommand = Command(PlayTrackAsync, () => _selectedTrack is not null);
        PreviewTrackCommand = Command(PreviewTrackAsync, () => _selectedTrack is not null);
        WarmUpTrackCommand = Command(WarmUpTrackAsync, () => _selectedTrack is not null);
    }

    /// <summary>Gets the teams.</summary>
    public ObservableCollection<TeamItem> Teams { get; } = [];

    /// <summary>Gets the selected team's entries.</summary>
    public ObservableCollection<EntryItem> Entries { get; } = [];

    /// <summary>Gets the selected entry's tracks.</summary>
    public ObservableCollection<TrackItem> Tracks { get; } = [];

    /// <summary>Gets or sets the selected team.</summary>
    public TeamItem? SelectedTeam
    {
        get => _selectedTeam;
        set
        {
            if (SetProperty(ref _selectedTeam, value))
            {
                FillEntries(null);
            }
        }
    }

    /// <summary>Gets or sets the selected entry.</summary>
    public EntryItem? SelectedEntry
    {
        get => _selectedEntry;
        set
        {
            if (SetProperty(ref _selectedEntry, value))
            {
                FillTracks(null);
            }
        }
    }

    /// <summary>Gets or sets the selected track.</summary>
    public TrackItem? SelectedTrack
    {
        get => _selectedTrack;
        set
        {
            if (SetProperty(ref _selectedTrack, value))
            {
                RaiseCanExecute();
            }
        }
    }

    /// <summary>Gets whether the event has no teams yet (the page's main empty state).</summary>
    public bool ShowNoTeams => _hasEvent && Teams.Count == 0;

    /// <summary>Gets whether the selected team has no entries.</summary>
    public bool ShowNoEntries => _selectedTeam is not null && Entries.Count == 0;

    /// <summary>Gets whether the selected entry has no music.</summary>
    public bool ShowNoTracks => _selectedEntry is not null && Tracks.Count == 0;

    /// <summary>Gets whether there are teams but none is selected.</summary>
    public bool ShowChooseTeam => _selectedTeam is null && Teams.Count > 0;

    /// <summary>Gets whether a team with entries is selected but no entry.</summary>
    public bool ShowChooseEntry => _selectedEntry is null && Entries.Count > 0;

    private int TrackIndex => _selectedTrack is null ? -1 : Tracks.IndexOf(_selectedTrack);

    /// <inheritdoc />
    public override async Task RefreshAsync(bool hasEvent)
    {
        _hasEvent = hasEvent;
        var keepTeam = _selectedTeam?.View.Team;
        var keepEntry = _selectedEntry?.View.Entry.Entry;
        var keepTrack = _selectedTrack?.View.Track;

        _teams = hasEvent ? await Context.Query(new GetTeams()).ConfigureAwait(true) : [];
        Teams.Clear();
        foreach (var team in _teams)
        {
            Teams.Add(new TeamItem(team));
        }

        // Set the fields directly so the columns are filled once, with the
        // previous selection restored, instead of being cleared in between.
        _selectedTeam = Teams.FirstOrDefault(t => t.View.Team == keepTeam);
        OnPropertyChanged(nameof(SelectedTeam));
        FillEntries(keepEntry);
        if (keepTrack is { } track)
        {
            SelectedTrack = Tracks.FirstOrDefault(t => t.View.Track == track);
        }
    }

    /// <summary>
    /// Shows something just made, selected, so the buttons for the next step
    /// (add an entry, add music) work at once instead of waiting for a click.
    /// </summary>
    private async Task RevealAsync(Domain.TeamId team, Domain.EntryId? entry = null, Domain.TrackId? track = null)
    {
        await RefreshAsync(_hasEvent).ConfigureAwait(true);
        SelectedTeam = Teams.FirstOrDefault(t => t.View.Team == team);
        if (entry is { } e)
        {
            SelectedEntry = Entries.FirstOrDefault(x => x.View.Entry.Entry == e);
        }

        if (track is { } t)
        {
            SelectedTrack = Tracks.FirstOrDefault(x => x.View.Track == t);
        }
    }

    private void FillEntries(Domain.EntryId? keep)
    {
        Entries.Clear();
        foreach (var entry in _selectedTeam?.View.Entries ?? [])
        {
            Entries.Add(new EntryItem(entry));
        }

        _selectedEntry = Entries.FirstOrDefault(e => e.View.Entry.Entry == keep);
        OnPropertyChanged(nameof(SelectedEntry));
        FillTracks(null);
    }

    private void FillTracks(Domain.TrackId? keep)
    {
        Tracks.Clear();
        foreach (var track in _selectedEntry?.View.Entry.Tracks ?? [])
        {
            Tracks.Add(new TrackItem(track));
        }

        _selectedTrack = Tracks.FirstOrDefault(t => t.View.Track == keep);
        OnPropertyChanged(nameof(SelectedTrack));
        foreach (var name in new[] { nameof(ShowNoTeams), nameof(ShowNoEntries), nameof(ShowNoTracks), nameof(ShowChooseTeam), nameof(ShowChooseEntry) })
        {
            OnPropertyChanged(name);
        }

        RaiseCanExecute();
    }

    private void RaiseCanExecute()
    {
        foreach (var command in new[]
                 {
                     AddTeamCommand, ImportEntriesCommand, EditTeamCommand, RemoveTeamCommand, AddEntryCommand, EditEntryCommand,
                     RemoveEntryCommand, AddTracksCommand, EditTrackCommand, RemoveTrackCommand,
                     MoveTrackUpCommand, MoveTrackDownCommand, PlayTrackCommand, PreviewTrackCommand, WarmUpTrackCommand, SetAnnouncementCommand,
                 })
        {
            command.RaiseCanExecuteChanged();
        }
    }
}

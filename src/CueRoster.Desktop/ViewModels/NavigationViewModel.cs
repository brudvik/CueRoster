using System.Collections.ObjectModel;
using CueRoster.Application.Queries;
using CueRoster.Application.Settings;
using CueRoster.Application.Venues;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;

namespace CueRoster.Desktop.ViewModels;

/// <summary>A row in the navigation pane: a hall, or a zone indented under its hall.</summary>
/// <param name="Hall">The hall (for zones: the hall it belongs to).</param>
/// <param name="Zone">The zone, or <see langword="null"/> for a hall row.</param>
/// <param name="Name">The name shown.</param>
/// <param name="Detail">A short count, such as "12 entries".</param>
public sealed record NavigationNode(HallId Hall, ZoneId? Zone, string Name, string Detail)
{
    /// <summary>Gets whether this row is a zone.</summary>
    public bool IsZone => Zone is not null;

    /// <summary>Gets whether this row is a hall.</summary>
    public bool IsHall => Zone is null;
}

/// <summary>
/// The navigation pane: halls and their zones. Choosing a zone shows its
/// program; it does not change which zone this computer plays (that is
/// chosen in the playback panel, so browsing can never redirect GO).
/// </summary>
public sealed class NavigationViewModel : PageViewModel
{
    private NavigationNode? _selected;

    /// <summary>Creates the pane.</summary>
    /// <param name="context">Dispatcher and dialogs.</param>
    public NavigationViewModel(UiContext context)
        : base(context)
    {
        AddHallCommand = Command(AddHallAsync, () => HasEvent);
        AddZoneCommand = Command(AddZoneAsync, () => _selected is not null);
        RenameCommand = Command(RenameAsync, () => _selected is not null);
        RemoveCommand = Command(RemoveAsync, () => _selected is not null);
    }

    /// <summary>Raised when a zone row is chosen.</summary>
    public event EventHandler<ZoneId>? ZoneChosen;

    /// <summary>Gets the rows.</summary>
    public ObservableCollection<NavigationNode> Nodes { get; } = [];

    /// <summary>Gets whether an event is open.</summary>
    public bool HasEvent { get; private set; }

    /// <summary>Gets whether to show the hint that the event has no halls yet.</summary>
    public bool ShowNoHalls => HasEvent && Nodes.Count == 0;

    /// <summary>Gets or sets the chosen row.</summary>
    public NavigationNode? Selected
    {
        get => _selected;
        set
        {
            if (SetProperty(ref _selected, value))
            {
                RaiseCanExecute();
                if (value?.Zone is { } zone)
                {
                    ZoneChosen?.Invoke(this, zone);
                }
            }
        }
    }

    /// <summary>Gets the command that adds a hall.</summary>
    public RelayCommand AddHallCommand { get; }

    /// <summary>Gets the command that adds a zone to the chosen hall.</summary>
    public RelayCommand AddZoneCommand { get; }

    /// <summary>Gets the command that renames the chosen hall or zone.</summary>
    public RelayCommand RenameCommand { get; }

    /// <summary>Gets the command that removes the chosen hall or zone.</summary>
    public RelayCommand RemoveCommand { get; }

    /// <summary>Gets the zone selected in the tree, if a zone (not a hall) is selected.</summary>
    public ZoneId? SelectedZone => Selected?.Zone;

    /// <summary>Selects the row of <paramref name="zone"/>, if shown.</summary>
    /// <param name="zone">The zone.</param>
    public void SelectZone(ZoneId zone) => Selected = Nodes.FirstOrDefault(n => n.Zone == zone);

    /// <inheritdoc />
    public override async Task RefreshAsync(bool hasEvent)
    {
        HasEvent = hasEvent;
        OnPropertyChanged(nameof(HasEvent));
        var keep = _selected;
        Nodes.Clear();
        if (hasEvent)
        {
            var overview = await Context.Query(new GetEventOverview()).ConfigureAwait(true);
            foreach (var hall in overview.Halls)
            {
                Nodes.Add(new NavigationNode(hall.Hall, null, hall.Name, Localizer.Count("Nav_Zones", hall.Zones.Count)));
                foreach (var zone in hall.Zones)
                {
                    Nodes.Add(new NavigationNode(
                        hall.Hall, zone.Zone, zone.Name, Localizer.Count("Nav_Entries", zone.ScheduledEntryCount)));
                }
            }
        }

        // Records compare by value, so look the row up by its ids instead.
        _selected = Nodes.FirstOrDefault(n => keep is not null && n.Hall == keep.Hall && n.Zone == keep.Zone);
        OnPropertyChanged(nameof(Selected));
        OnPropertyChanged(nameof(ShowNoHalls));
        RaiseCanExecute();
    }

    private async Task AddHallAsync()
    {
        var remembered = await Context.Query(new GetRememberedNames()).ConfigureAwait(true);
        var halls = NameSuggestions.Combine([], remembered.Halls, Nodes.Where(n => n.Zone is null).Select(n => n.Name));
        var values = await Context.Ui.PromptAsync(
            Localizer.Get("Cmd_AddHall"), new InputField(Localizer.Get("Field_Name")) { Completions = halls }).ConfigureAwait(true);
        if (values is not null)
        {
            // Selected at once, so "New zone" works for the hall just made.
            var hall = await Context.Send(new AddHall(values[0])).ConfigureAwait(true);
            await RefreshAsync(true).ConfigureAwait(true);
            Selected = Nodes.FirstOrDefault(n => n.Hall == hall && n.Zone is null);
        }
    }

    private async Task AddZoneAsync()
    {
        var hall = _selected!.Hall;
        var values = await Context.Ui.PromptAsync(Localizer.Get("Cmd_AddZone"), new InputField(Localizer.Get("Field_Name")))
            .ConfigureAwait(true);
        if (values is not null)
        {
            var zone = await Context.Send(new AddZone(hall, values[0])).ConfigureAwait(true);
            await RefreshAsync(true).ConfigureAwait(true);
            SelectZone(zone);
        }
    }

    private async Task RenameAsync()
    {
        var node = _selected!;
        var values = await Context.Ui.PromptAsync(
            Localizer.Get("Cmd_Rename"), new InputField(Localizer.Get("Field_Name"), node.Name)).ConfigureAwait(true);
        if (values is null)
        {
            return;
        }

        await (node.Zone is { } zone
            ? Context.Send(new RenameZone(zone, values[0]))
            : Context.Send(new RenameHall(node.Hall, values[0]))).ConfigureAwait(true);
    }

    private async Task RemoveAsync()
    {
        var node = _selected!;
        var question = Localizer.Format(node.IsZone ? "Confirm_RemoveZone" : "Confirm_RemoveHall", node.Name);
        if (await Context.Ui.ConfirmAsync(Localizer.Get("Cmd_Remove"), question, allowCancel: false).ConfigureAwait(true)
            != DialogChoice.Yes)
        {
            return;
        }

        await (node.Zone is { } zone
            ? Context.Send(new RemoveZone(zone))
            : Context.Send(new RemoveHall(node.Hall))).ConfigureAwait(true);
    }

    private void RaiseCanExecute()
    {
        AddHallCommand.RaiseCanExecuteChanged();
        AddZoneCommand.RaiseCanExecuteChanged();
        RenameCommand.RaiseCanExecuteChanged();
        RemoveCommand.RaiseCanExecuteChanged();
    }
}

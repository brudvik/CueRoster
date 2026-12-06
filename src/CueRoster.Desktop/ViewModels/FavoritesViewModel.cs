using System.Collections.ObjectModel;
using CueRoster.Application.Favorites;
using CueRoster.Application.Music;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Application.Settings;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;

namespace CueRoster.Desktop.ViewModels;

/// <summary>
/// A favorite in the list. A click opens its choices (play now, rename,
/// remove) rather than playing at once, so a stray click never cuts into the
/// show; its key (Ctrl+1 to Ctrl+9) still plays it at once.
/// </summary>
public sealed class FavoriteItem
{
    /// <summary>Creates the item.</summary>
    /// <param name="favorite">The favorite.</param>
    /// <param name="title">Its title.</param>
    /// <param name="duration">Its playing time.</param>
    /// <param name="isMachine">Whether it is stored on this computer rather than in the event.</param>
    /// <param name="play">Plays it.</param>
    /// <param name="rename">Asks for a new title.</param>
    /// <param name="remove">Asks, then removes it.</param>
    public FavoriteItem(
        FavoriteId favorite, string title, TimeSpan duration, bool isMachine,
        Func<Task> play, Func<FavoriteItem, Task> rename, Func<FavoriteItem, Task> remove)
    {
        ArgumentNullException.ThrowIfNull(rename);
        ArgumentNullException.ThrowIfNull(remove);
        Favorite = favorite;
        Title = title;
        IsMachine = isMachine;
        DurationText = TimeText.Format(duration);
        PlayCommand = new RelayCommand(play);
        RenameCommand = new RelayCommand(() => rename(this));
        RemoveCommand = new RelayCommand(() => remove(this));
    }

    /// <summary>Gets whether the favorite is stored on this computer (not in the event).</summary>
    public bool IsMachine { get; }

    /// <summary>Gets the favorite.</summary>
    public FavoriteId Favorite { get; }

    /// <summary>Gets the title.</summary>
    public string Title { get; }

    /// <summary>Gets the playing time.</summary>
    public string DurationText { get; }

    /// <summary>Gets the command that plays the favorite.</summary>
    public RelayCommand PlayCommand { get; }

    /// <summary>Gets the command that renames the favorite.</summary>
    public RelayCommand RenameCommand { get; }

    /// <summary>Gets the command that removes the favorite.</summary>
    public RelayCommand RemoveCommand { get; }

    /// <summary>Gets the label of the play choice, with the key when it has one: "Play now (Ctrl+1)".</summary>
    public string PlayText => HasShortcut ? Localizer.Format("Favorite_PlayNowKey", Shortcut) : Localizer.Get("Favorite_PlayNow");

    /// <summary>Gets the row's tooltip: a click shows the choices, and the key plays at once.</summary>
    public string Tip => HasShortcut ? Localizer.Format("Favorite_TipKey", Shortcut) : Localizer.Get("Favorite_Tip");

    /// <summary>Gets the key that plays it, such as "Ctrl+1", or empty after the ninth.</summary>
    public string Shortcut { get; internal set; } = string.Empty;

    /// <summary>Gets whether it has a key.</summary>
    public bool HasShortcut => Shortcut.Length > 0;
}

/// <summary>
/// The favorites lists in the playback panel: the event's favorites (shared
/// with everyone who opens the event) and this computer's own. Playing a
/// favorite keeps the place in the program.
/// </summary>
public sealed class FavoritesViewModel : PageViewModel
{
    private bool _hasEvent;

    /// <summary>Creates the list.</summary>
    /// <param name="context">Dispatcher and dialogs.</param>
    public FavoritesViewModel(UiContext context)
        : base(context)
    {
        AddCommand = Command(() => AddAsync(machine: false), () => _hasEvent);
        AddMachineCommand = Command(() => AddAsync(machine: true));
    }

    /// <summary>Gets the event's favorites.</summary>
    public ObservableCollection<FavoriteItem> Items { get; } = [];

    /// <summary>Gets this computer's favorites.</summary>
    public ObservableCollection<FavoriteItem> MachineItems { get; } = [];

    /// <summary>Gets the command that imports music files as favorites of the event.</summary>
    public RelayCommand AddCommand { get; }

    /// <summary>Gets the command that imports music files as favorites of this computer.</summary>
    public RelayCommand AddMachineCommand { get; }

    /// <summary>Plays the favorite with a number key (1–9, as listed); nothing when there is no such favorite.</summary>
    /// <param name="number">The number, 1–9.</param>
    public void PlayNumber(int number)
    {
        if (Items.Concat(MachineItems).ElementAtOrDefault(number - 1) is { } item)
        {
            item.PlayCommand.TryExecute();
        }
    }

    /// <inheritdoc />
    public override async Task RefreshAsync(bool hasEvent)
    {
        _hasEvent = hasEvent;
        Items.Clear();
        MachineItems.Clear();
        if (hasEvent)
        {
            foreach (var favorite in await Context.Query(new GetFavorites()).ConfigureAwait(true))
            {
                var id = favorite.Favorite;
                Items.Add(new FavoriteItem(id, favorite.Title, favorite.Duration, isMachine: false,
                    () => Context.RunAsync(() => Context.Send(new PlayFavorite(id))), RenameItem, RemoveItem));
            }
        }

        // Machine favorites need an open event only to be played (the player
        // follows the session); they are listed always.
        foreach (var favorite in (await Context.Query(new GetMachineSettings()).ConfigureAwait(true)).Favorites)
        {
            var id = favorite.Id;
            MachineItems.Add(new FavoriteItem(id, favorite.Title, favorite.Asset.Duration, isMachine: true,
                () => Context.RunAsync(() => Context.Send(new PlayMachineFavorite(id))), RenameItem, RemoveItem));
        }

        // Ctrl+1 to Ctrl+9 play the first nine, event favorites first, as listed.
        var number = 0;
        foreach (var item in Items.Concat(MachineItems).Take(9))
        {
            item.Shortcut = $"Ctrl+{++number}";
        }

        AddCommand.RaiseCanExecuteChanged();
    }

    private async Task AddAsync(bool machine)
    {
        foreach (var path in await Context.Ui.PickAudioFilesAsync().ConfigureAwait(true))
        {
            var asset = await Context.Send(new ImportAudio(path)).ConfigureAwait(true);
            var title = Path.GetFileNameWithoutExtension(path);
            _ = machine
                ? await Context.Send(new AddMachineFavorite(title, asset)).ConfigureAwait(true)
                : await Context.Send(new AddFavorite(title, asset)).ConfigureAwait(true);
        }

        // Machine favorites are not part of the event, so the session does
        // not announce them; refresh here.
        await RefreshAsync(_hasEvent).ConfigureAwait(true);
    }

    // Through RunAsync, as the page's own commands, so a refused change is shown rather than thrown.
    private Task<bool> RenameItem(FavoriteItem item) => Context.RunAsync(() => RenameAsync(item));

    private Task<bool> RemoveItem(FavoriteItem item) => Context.RunAsync(() => RemoveAsync(item));

    private async Task RenameAsync(FavoriteItem item)
    {
        var values = await Context.Ui.PromptAsync(
            Localizer.Get("Cmd_Rename"), new InputField(Localizer.Get("Field_Title"), item.Title)).ConfigureAwait(true);
        if (values is not null)
        {
            _ = item.IsMachine
                ? await Context.Send(new RenameMachineFavorite(item.Favorite, values[0])).ConfigureAwait(true)
                : await Context.Send(new RenameFavorite(item.Favorite, values[0])).ConfigureAwait(true);
            await RefreshAsync(_hasEvent).ConfigureAwait(true);
        }
    }

    private async Task RemoveAsync(FavoriteItem item)
    {
        if (await Context.Ui.ConfirmAsync(
                Localizer.Get("Cmd_Remove"), Localizer.Format("Confirm_RemoveFavorite", item.Title), allowCancel: false)
            .ConfigureAwait(true) == DialogChoice.Yes)
        {
            _ = item.IsMachine
                ? await Context.Send(new RemoveMachineFavorite(item.Favorite)).ConfigureAwait(true)
                : await Context.Send(new RemoveFavorite(item.Favorite)).ConfigureAwait(true);
            await RefreshAsync(_hasEvent).ConfigureAwait(true);
        }
    }
}

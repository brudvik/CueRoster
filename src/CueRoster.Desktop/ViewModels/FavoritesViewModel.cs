using System.Collections.ObjectModel;
using CueRoster.Application.Favorites;
using CueRoster.Application.Music;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;

namespace CueRoster.Desktop.ViewModels;

/// <summary>A favorite with a button that plays it at once.</summary>
public sealed class FavoriteItem
{
    /// <summary>Creates the item.</summary>
    /// <param name="view">The favorite.</param>
    /// <param name="play">Plays it.</param>
    public FavoriteItem(FavoriteView view, Func<Task> play)
    {
        ArgumentNullException.ThrowIfNull(view);
        Favorite = view.Favorite;
        Title = view.Title;
        DurationText = TimeText.Format(view.Duration);
        PlayCommand = new RelayCommand(play);
    }

    /// <summary>Gets the favorite.</summary>
    public FavoriteId Favorite { get; }

    /// <summary>Gets the title.</summary>
    public string Title { get; }

    /// <summary>Gets the playing time.</summary>
    public string DurationText { get; }

    /// <summary>Gets the command that plays the favorite.</summary>
    public RelayCommand PlayCommand { get; }
}

/// <summary>
/// The favorites list in the playback panel: music always one click away,
/// such as break music. Playing a favorite keeps the place in the program.
/// </summary>
public sealed class FavoritesViewModel : PageViewModel
{
    private FavoriteItem? _selected;
    private bool _hasEvent;

    /// <summary>Creates the list.</summary>
    /// <param name="context">Dispatcher and dialogs.</param>
    public FavoritesViewModel(UiContext context)
        : base(context)
    {
        AddCommand = Command(AddAsync, () => _hasEvent);
        RenameCommand = Command(RenameAsync, () => _selected is not null);
        RemoveCommand = Command(RemoveAsync, () => _selected is not null);
    }

    /// <summary>Gets the favorites.</summary>
    public ObservableCollection<FavoriteItem> Items { get; } = [];

    /// <summary>Gets or sets the selected favorite.</summary>
    public FavoriteItem? Selected
    {
        get => _selected;
        set
        {
            if (SetProperty(ref _selected, value))
            {
                RenameCommand.RaiseCanExecuteChanged();
                RemoveCommand.RaiseCanExecuteChanged();
            }
        }
    }

    /// <summary>Gets the command that imports music files as favorites.</summary>
    public RelayCommand AddCommand { get; }

    /// <summary>Gets the command that renames the selected favorite.</summary>
    public RelayCommand RenameCommand { get; }

    /// <summary>Gets the command that removes the selected favorite.</summary>
    public RelayCommand RemoveCommand { get; }

    /// <inheritdoc />
    public override async Task RefreshAsync(bool hasEvent)
    {
        _hasEvent = hasEvent;
        var keep = _selected?.Favorite;
        Items.Clear();
        if (hasEvent)
        {
            foreach (var favorite in await Context.Query(new GetFavorites()).ConfigureAwait(true))
            {
                var id = favorite.Favorite;
                Items.Add(new FavoriteItem(favorite, () => Context.RunAsync(() => Context.Send(new PlayFavorite(id)))));
            }
        }

        Selected = Items.FirstOrDefault(i => i.Favorite == keep);
        AddCommand.RaiseCanExecuteChanged();
    }

    private async Task AddAsync()
    {
        foreach (var path in await Context.Ui.PickAudioFilesAsync().ConfigureAwait(true))
        {
            var asset = await Context.Send(new ImportAudio(path)).ConfigureAwait(true);
            await Context.Send(new AddFavorite(Path.GetFileNameWithoutExtension(path), asset)).ConfigureAwait(true);
        }
    }

    private async Task RenameAsync()
    {
        var item = _selected!;
        var values = await Context.Ui.PromptAsync(
            Localizer.Get("Cmd_Rename"), new InputField(Localizer.Get("Field_Title"), item.Title)).ConfigureAwait(true);
        if (values is not null)
        {
            await Context.Send(new RenameFavorite(item.Favorite, values[0])).ConfigureAwait(true);
        }
    }

    private async Task RemoveAsync()
    {
        var item = _selected!;
        if (await Context.Ui.ConfirmAsync(
                Localizer.Get("Cmd_Remove"), Localizer.Format("Confirm_RemoveFavorite", item.Title), allowCancel: false)
            .ConfigureAwait(true) == DialogChoice.Yes)
        {
            await Context.Send(new RemoveFavorite(item.Favorite)).ConfigureAwait(true);
        }
    }
}

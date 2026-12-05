using CueRoster.Domain.Music;

namespace CueRoster.Domain;

// Event favorites: tracks set up by the organiser and shared with every zone.
// Machine favorites (one PC only) are stored outside the event.
public sealed partial class CompetitionEvent
{
    /// <summary>Adds an event favorite at the end of the list.</summary>
    /// <param name="title">The name shown on the button.</param>
    /// <param name="asset">The music to play.</param>
    /// <returns>The identifier of the new favorite.</returns>
    /// <exception cref="DomainException">The title is invalid.</exception>
    public FavoriteId AddFavorite(string title, AudioAsset asset)
    {
        var favorite = new Favorite(FavoriteId.New(), title, asset);
        _favorites.Add(favorite);
        return favorite.Id;
    }

    /// <summary>Renames an event favorite.</summary>
    /// <param name="favoriteId">The favorite.</param>
    /// <param name="title">The new name.</param>
    /// <exception cref="DomainException">The favorite does not exist, or the title is invalid.</exception>
    public void RenameFavorite(FavoriteId favoriteId, string title) => GetFavorite(favoriteId).Rename(title);

    /// <summary>Moves an event favorite; its position decides its shortcut key (F1, F2, …).</summary>
    /// <param name="favoriteId">The favorite.</param>
    /// <param name="newIndex">The position after the move.</param>
    /// <exception cref="DomainException">The favorite does not exist, or the position is invalid.</exception>
    public void MoveFavorite(FavoriteId favoriteId, int newIndex)
    {
        if (!_favorites.Move(favorite => favorite.Id == favoriteId, newIndex))
        {
            throw Guard.NotFound("Favorite", favoriteId);
        }
    }

    /// <summary>Removes an event favorite.</summary>
    /// <param name="favoriteId">The favorite.</param>
    /// <exception cref="DomainException">The favorite does not exist.</exception>
    public void RemoveFavorite(FavoriteId favoriteId) => _favorites.Remove(GetFavorite(favoriteId));

    /// <summary>Gets an event favorite, or throws when it does not exist.</summary>
    private Favorite GetFavorite(FavoriteId favoriteId) =>
        _favorites.Find(favorite => favorite.Id == favoriteId) ?? throw Guard.NotFound("Favorite", favoriteId);
}

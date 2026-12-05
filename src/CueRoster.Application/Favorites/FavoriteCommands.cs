using CueRoster.Application.Auditing;
using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Domain;
using CueRoster.Domain.Music;

namespace CueRoster.Application.Favorites;

// Event favorites, shared with every zone. Machine favorites (one PC only)
// are stored by the infrastructure layer and get their own commands there.

/// <summary>Adds an event favorite.</summary>
/// <param name="Title">The name shown on the button.</param>
/// <param name="Asset">The music to play, already imported and hashed.</param>
public sealed record AddFavorite(string Title, AudioAsset Asset) : ICommand<FavoriteId>, IEventChange;

/// <summary>Renames an event favorite.</summary>
/// <param name="Favorite">The favorite.</param>
/// <param name="Title">The new name.</param>
public sealed record RenameFavorite(FavoriteId Favorite, string Title) : ICommand<Unit>, IEventChange;

/// <summary>Moves an event favorite; its position decides its shortcut key (F1, F2, …).</summary>
/// <param name="Favorite">The favorite.</param>
/// <param name="NewIndex">The position after the move.</param>
public sealed record MoveFavorite(FavoriteId Favorite, int NewIndex) : ICommand<Unit>, IEventChange;

/// <summary>Removes an event favorite.</summary>
/// <param name="Favorite">The favorite.</param>
public sealed record RemoveFavorite(FavoriteId Favorite) : ICommand<Unit>, IEventChange;

/// <summary>Handles <see cref="AddFavorite"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class AddFavoriteHandler(IEventSession session) : EventCommandHandler<AddFavorite, FavoriteId>(session)
{
    /// <inheritdoc />
    protected override FavoriteId Execute(CompetitionEvent evt, AddFavorite command) =>
        evt.AddFavorite(command.Title, command.Asset);
}

/// <summary>Handles <see cref="RenameFavorite"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class RenameFavoriteHandler(IEventSession session) : EventCommandHandler<RenameFavorite, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, RenameFavorite command)
    {
        evt.RenameFavorite(command.Favorite, command.Title);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="MoveFavorite"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class MoveFavoriteHandler(IEventSession session) : EventCommandHandler<MoveFavorite, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, MoveFavorite command)
    {
        evt.MoveFavorite(command.Favorite, command.NewIndex);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="RemoveFavorite"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class RemoveFavoriteHandler(IEventSession session) : EventCommandHandler<RemoveFavorite, Unit>(session)
{
    /// <inheritdoc />
    protected override Unit Execute(CompetitionEvent evt, RemoveFavorite command)
    {
        evt.RemoveFavorite(command.Favorite);
        return Unit.Value;
    }
}

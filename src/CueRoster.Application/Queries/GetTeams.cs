using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Domain;
using CueRoster.Domain.Music;

namespace CueRoster.Application.Queries;

/// <summary>Reads every team with its entries and tracks, for the Teams page and the program's entry list.</summary>
public sealed record GetTeams : IQuery<IReadOnlyList<TeamView>>;

/// <summary>A team and its entries.</summary>
/// <param name="Team">The team.</param>
/// <param name="Name">The team's name.</param>
/// <param name="Club">The club, if given.</param>
/// <param name="Entries">The entries, each with where it is scheduled.</param>
public sealed record TeamView(TeamId Team, string Name, string? Club, IReadOnlyList<TeamEntryView> Entries);

/// <summary>An entry with the zone it is scheduled in.</summary>
/// <param name="Entry">The entry with its tracks.</param>
/// <param name="ScheduledZone">The zone whose program contains it, or <see langword="null"/>.</param>
/// <param name="ScheduledZoneName">That zone's name.</param>
public sealed record TeamEntryView(EntryView Entry, ZoneId? ScheduledZone, string? ScheduledZoneName);

/// <summary>Handles <see cref="GetTeams"/>.</summary>
/// <param name="session">The open event.</param>
public sealed class GetTeamsHandler(IEventSession session)
    : EventQueryHandler<GetTeams, IReadOnlyList<TeamView>>(session)
{
    /// <inheritdoc />
    protected override IReadOnlyList<TeamView> Read(CompetitionEvent evt, GetTeams query) =>
        evt.Teams
            .Select(team => new TeamView(
                team.Id,
                team.Name,
                team.Club,
                team.Entries
                    .Select(entry =>
                    {
                        var zone = evt.FindScheduledZone(entry.Id);
                        return new TeamEntryView(
                            GetRunOrderHandler.ToView(evt, entry), zone, zone is { } z ? evt.GetZone(z).Name : null);
                    })
                    .ToList()))
            .ToList();
}

/// <summary>Reads the event's favorites, in their order.</summary>
public sealed record GetFavorites : IQuery<IReadOnlyList<FavoriteView>>;

/// <summary>A favorite for the screen.</summary>
/// <param name="Favorite">The favorite.</param>
/// <param name="Title">Its title.</param>
/// <param name="FileName">The original file name.</param>
/// <param name="Duration">The playing time.</param>
public sealed record FavoriteView(FavoriteId Favorite, string Title, string FileName, TimeSpan Duration);

/// <summary>Handles <see cref="GetFavorites"/>.</summary>
/// <param name="session">The open event.</param>
public sealed class GetFavoritesHandler(IEventSession session)
    : EventQueryHandler<GetFavorites, IReadOnlyList<FavoriteView>>(session)
{
    /// <inheritdoc />
    protected override IReadOnlyList<FavoriteView> Read(CompetitionEvent evt, GetFavorites query) =>
        evt.Favorites.Select(ToView).ToList();

    private static FavoriteView ToView(Favorite favorite) =>
        new(favorite.Id, favorite.Title, favorite.Asset.FileName, favorite.Asset.Duration);
}

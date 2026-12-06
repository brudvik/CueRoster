namespace CueRoster.Domain.Music;

/// <summary>
/// A track that is always one click away during a show, such as break music,
/// a fanfare or music for the prize-giving.
/// </summary>
/// <remarks>
/// Favorites exist at two levels. Event favorites are part of the event
/// document, set up by the organiser and shared with every zone. Machine
/// favorites belong to one PC and are stored outside the event. Both use this
/// type; where it is stored decides its level.
/// </remarks>
public sealed class Favorite
{
    /// <summary>Creates a favorite.</summary>
    /// <param name="id">The identifier.</param>
    /// <param name="title">The name shown on the button.</param>
    /// <param name="asset">The music to play.</param>
    /// <exception cref="DomainException">The title is invalid.</exception>
    public Favorite(FavoriteId id, string title, AudioAsset asset)
    {
        ArgumentNullException.ThrowIfNull(asset);
        Id = id;
        Title = Guard.Name(title, "Favorite");
        Asset = asset;
    }

    /// <summary>Gets the identifier.</summary>
    public FavoriteId Id { get; }

    /// <summary>Gets the name shown on the button.</summary>
    public string Title { get; private set; }

    /// <summary>Gets the music to play.</summary>
    public AudioAsset Asset { get; private set; }

    /// <summary>Records the music's measured loudness (the file itself is unchanged).</summary>
    /// <param name="loudness">The measurement.</param>
    internal void SetLoudness(Loudness loudness) => Asset = Asset with { Loudness = loudness };

    /// <summary>Renames the favorite.</summary>
    /// <param name="title">The new name.</param>
    /// <exception cref="DomainException">The title is invalid.</exception>
    public void Rename(string title) => Title = Guard.Name(title, "Favorite");
}

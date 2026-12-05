using CueRoster.Application.Messaging;
using CueRoster.Application.Playback;

namespace CueRoster.Application.Queries;

/// <summary>
/// Reads what plays and what GO starts next. The screen asks several times a
/// second; the answer is a small snapshot and costs almost nothing.
/// </summary>
public sealed record GetPlaybackStatus : IQuery<PlaybackStatus>;

/// <summary>Handles <see cref="GetPlaybackStatus"/>.</summary>
/// <param name="player">The player.</param>
public sealed class GetPlaybackStatusHandler(ShowPlayer player) : IQueryHandler<GetPlaybackStatus, PlaybackStatus>
{
    /// <inheritdoc />
    public Task<PlaybackStatus> HandleAsync(GetPlaybackStatus query, CancellationToken cancellationToken) =>
        Task.FromResult(player.GetStatus());
}

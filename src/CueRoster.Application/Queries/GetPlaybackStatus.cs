using CueRoster.Application.Messaging;
using CueRoster.Application.Playback;
using CueRoster.Application.Reports;
using CueRoster.Application.Session;

namespace CueRoster.Application.Queries;

/// <summary>
/// Reads what plays and what GO starts next. The screen asks several times a
/// second; the answer is a small snapshot and costs almost nothing.
/// </summary>
public sealed record GetPlaybackStatus : IQuery<PlaybackStatus>;

/// <summary>
/// Handles <see cref="GetPlaybackStatus"/>. It also writes the tracks that
/// finished since the last call to the change log: the screen asks on the UI
/// thread ten times a second, so the event is only ever changed there.
/// </summary>
/// <param name="player">The player.</param>
/// <param name="session">The open event, for the played tracks.</param>
/// <param name="time">The clock.</param>
public sealed class GetPlaybackStatusHandler(ShowPlayer player, IEventSession session, TimeProvider time) : IQueryHandler<GetPlaybackStatus, PlaybackStatus>
{
    /// <inheritdoc />
    public Task<PlaybackStatus> HandleAsync(GetPlaybackStatus query, CancellationToken cancellationToken)
    {
        if (player.TakePlayed() is { Count: > 0 } played)
        {
            PlayedTrackLog.Write(session, time, played);
        }

        return Task.FromResult(player.GetStatus());
    }
}

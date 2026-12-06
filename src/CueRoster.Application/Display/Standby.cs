using CueRoster.Application.Messaging;
using CueRoster.Application.Playback;
using CueRoster.Application.Session;
using CueRoster.Domain;

namespace CueRoster.Application.Display;

// A standby computer: it has the same event, follows the computer that runs
// a zone, and takes over at the operator's word when that computer stops.

/// <summary>Where a computer's player is, shared with its hall screen once a second.</summary>
/// <param name="Event">The event (a standby needs the same event file).</param>
/// <param name="PlayingItem">The program line playing, or <see langword="null"/>.</param>
/// <param name="PlayingTrack">The track playing, or <see langword="null"/>.</param>
/// <param name="ElapsedMs">How far the playing track has come, from its start point.</param>
/// <param name="IsPlaying">Whether music plays (not paused).</param>
/// <param name="NextItem">The line GO starts next, or <see langword="null"/> at the end.</param>
/// <param name="NextTrack">The track of <paramref name="NextItem"/> GO starts next.</param>
public sealed record ShowPosition(
    Guid Event, Guid? PlayingItem, Guid? PlayingTrack, long ElapsedMs, bool IsPlaying, Guid? NextItem, int NextTrack)
{
    /// <summary>Reads the position from the player's status.</summary>
    /// <param name="evt">The open event.</param>
    /// <param name="status">The player's status.</param>
    /// <returns>The position.</returns>
    public static ShowPosition From(CompetitionEvent evt, PlaybackStatus status)
    {
        ArgumentNullException.ThrowIfNull(evt);
        ArgumentNullException.ThrowIfNull(status);
        var program = status.Source == PlaybackSource.Program && status.State != PlaybackState.Idle;
        return new ShowPosition(
            evt.Id.Value,
            program ? status.CurrentItem?.Value : null,
            program ? status.Track?.Value : null,
            program ? (long)status.Elapsed.TotalMilliseconds : 0,
            program && status.State == PlaybackState.Playing,
            status.NextItem?.Value,
            status.NextTrackIndex);
    }
}

/// <summary>
/// Takes over a zone from another computer: GO continues where it was. With
/// <see cref="ResumeAt"/>, the track it was playing starts again at once from
/// there; without, GO is ready for the next cue and nothing plays.
/// </summary>
/// <param name="Zone">The zone.</param>
/// <param name="Position">Where the other computer was.</param>
/// <param name="ResumeAt">Where to resume the playing track, or <see langword="null"/> to wait for GO.</param>
public sealed record TakeOverZone(ZoneId Zone, ShowPosition Position, TimeSpan? ResumeAt) : ICommand<bool>;

/// <summary>Handles <see cref="TakeOverZone"/>.</summary>
/// <param name="session">The open event.</param>
/// <param name="player">The player.</param>
public sealed class TakeOverZoneHandler(IEventSession session, ShowPlayer player) : ICommandHandler<TakeOverZone, bool>
{
    /// <inheritdoc />
    /// <returns><see langword="false"/> when the event or the program lines differ from the other computer's.</returns>
    public Task<bool> HandleAsync(TakeOverZone command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var evt = session.RequireCurrent();
        var position = command.Position;
        if (position.Event != evt.Id.Value || evt.Halls.SelectMany(h => h.Zones).All(z => z.Id != command.Zone))
        {
            return Task.FromResult(false);
        }

        player.SelectZone(command.Zone);
        if (command.ResumeAt is { } at && position is { PlayingItem: { } item, PlayingTrack: { } track })
        {
            var entry = evt.GetRunOrder(command.Zone).Items.FirstOrDefault(i => i.Id.Value == item)?.EntryId;
            var index = entry is { } e ? evt.GetEntry(e).Tracks.ToList().FindIndex(t => t.Id.Value == track) : -1;
            if (index < 0 || !player.CueItem(new ProgramItemId(item), index) || !player.Go())
            {
                return Task.FromResult(false);
            }

            player.Seek(at);
            return Task.FromResult(true);
        }

        // Ready for the next cue: what the other computer's GO would have started.
        return Task.FromResult(position.NextItem is not { } next || player.CueItem(new ProgramItemId(next), position.NextTrack));
    }
}

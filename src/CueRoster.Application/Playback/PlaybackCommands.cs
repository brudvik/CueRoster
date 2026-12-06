using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Application.Settings;
using CueRoster.Domain;

namespace CueRoster.Application.Playback;

// Playback commands. They change what is heard, not the event, so they are
// not IEventChange and do not appear in the change log or mark the document
// as changed. Each handler simply forwards to the ShowPlayer.

/// <summary>Starts the next cue of the program. Returns <see langword="false"/> at the end.</summary>
public sealed record Go : ICommand<bool>;

/// <summary>Moves the program cursor one cue back.</summary>
public sealed record StepBack : ICommand<Unit>;

/// <summary>Moves the program cursor one cue forward (skip).</summary>
public sealed record StepForward : ICommand<Unit>;

/// <summary>Makes a program line the next cue.</summary>
/// <param name="Item">The line.</param>
public sealed record CueProgramItem(ProgramItemId Item) : ICommand<bool>;

/// <summary>Plays one track by hand, outside the program order.</summary>
/// <param name="Entry">The entry.</param>
/// <param name="Track">The track.</param>
public sealed record PlayTrack(EntryId Entry, TrackId Track) : ICommand<Unit>;

/// <summary>Plays a favorite, for example break music.</summary>
/// <param name="Favorite">The favorite.</param>
public sealed record PlayFavorite(FavoriteId Favorite) : ICommand<Unit>;

/// <summary>Plays a favorite stored on this computer.</summary>
/// <param name="Favorite">The machine favorite.</param>
public sealed record PlayMachineFavorite(FavoriteId Favorite) : ICommand<Unit>;

/// <summary>Pauses or resumes what plays.</summary>
public sealed record TogglePause : ICommand<Unit>;

/// <summary>Stops what plays.</summary>
/// <param name="Fade">Fade-out time; zero stops at once.</param>
public sealed record StopPlayback(TimeSpan Fade) : ICommand<Unit>;

/// <summary>Chooses the zone whose program GO plays.</summary>
/// <param name="Zone">The zone, or <see langword="null"/> for the operator's zone.</param>
public sealed record SelectPlaybackZone(ZoneId? Zone) : ICommand<Unit>;

/// <summary>Chooses the sound device.</summary>
/// <param name="DeviceIndex">Index from <see cref="IAudioDevices"/>, or <see langword="null"/> for the default.</param>
public sealed record SelectAudioDevice(int? DeviceIndex) : ICommand<Unit>;

/// <summary>Base for handlers that forward a playback command to the player.</summary>
/// <typeparam name="TCommand">The command.</typeparam>
/// <typeparam name="TResult">Its result.</typeparam>
/// <param name="player">The player.</param>
public abstract class PlaybackHandler<TCommand, TResult>(ShowPlayer player) : ICommandHandler<TCommand, TResult>
    where TCommand : ICommand<TResult>
{
    /// <inheritdoc />
    public Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return Task.FromResult(Execute(player, command));
    }

    /// <summary>Performs the command.</summary>
    /// <param name="player">The player.</param>
    /// <param name="command">The command.</param>
    /// <returns>The result.</returns>
    protected abstract TResult Execute(ShowPlayer player, TCommand command);
}

/// <summary>Handles <see cref="Go"/>.</summary>
/// <param name="player">The player.</param>
public sealed class GoHandler(ShowPlayer player) : PlaybackHandler<Go, bool>(player)
{
    /// <inheritdoc />
    protected override bool Execute(ShowPlayer player, Go command) => player.Go();
}

/// <summary>Handles <see cref="StepBack"/>.</summary>
/// <param name="player">The player.</param>
public sealed class StepBackHandler(ShowPlayer player) : PlaybackHandler<StepBack, Unit>(player)
{
    /// <inheritdoc />
    protected override Unit Execute(ShowPlayer player, StepBack command)
    {
        player.StepBack();
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="StepForward"/>.</summary>
/// <param name="player">The player.</param>
public sealed class StepForwardHandler(ShowPlayer player) : PlaybackHandler<StepForward, Unit>(player)
{
    /// <inheritdoc />
    protected override Unit Execute(ShowPlayer player, StepForward command)
    {
        player.StepForward();
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="CueProgramItem"/>.</summary>
/// <param name="player">The player.</param>
public sealed class CueProgramItemHandler(ShowPlayer player) : PlaybackHandler<CueProgramItem, bool>(player)
{
    /// <inheritdoc />
    protected override bool Execute(ShowPlayer player, CueProgramItem command) => player.CueItem(command.Item);
}

/// <summary>Handles <see cref="PlayTrack"/>.</summary>
/// <param name="player">The player.</param>
public sealed class PlayTrackHandler(ShowPlayer player) : PlaybackHandler<PlayTrack, Unit>(player)
{
    /// <inheritdoc />
    protected override Unit Execute(ShowPlayer player, PlayTrack command)
    {
        player.PlayTrack(command.Entry, command.Track);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="PlayFavorite"/>.</summary>
/// <param name="player">The player.</param>
public sealed class PlayFavoriteHandler(ShowPlayer player) : PlaybackHandler<PlayFavorite, Unit>(player)
{
    /// <inheritdoc />
    protected override Unit Execute(ShowPlayer player, PlayFavorite command)
    {
        player.PlayFavorite(command.Favorite);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="TogglePause"/>.</summary>
/// <param name="player">The player.</param>
public sealed class TogglePauseHandler(ShowPlayer player) : PlaybackHandler<TogglePause, Unit>(player)
{
    /// <inheritdoc />
    protected override Unit Execute(ShowPlayer player, TogglePause command)
    {
        player.TogglePause();
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="StopPlayback"/>.</summary>
/// <param name="player">The player.</param>
public sealed class StopPlaybackHandler(ShowPlayer player) : PlaybackHandler<StopPlayback, Unit>(player)
{
    /// <inheritdoc />
    protected override Unit Execute(ShowPlayer player, StopPlayback command)
    {
        player.Stop(command.Fade);
        return Unit.Value;
    }
}

/// <summary>
/// Handles <see cref="SelectPlaybackZone"/>, and remembers the zone for this
/// event on this computer, so reopening the event picks it again.
/// </summary>
/// <param name="player">The player.</param>
/// <param name="session">The open event.</param>
/// <param name="settings">This computer's settings.</param>
public sealed class SelectPlaybackZoneHandler(ShowPlayer player, IEventSession session, IMachineSettingsStore settings)
    : PlaybackHandler<SelectPlaybackZone, Unit>(player)
{
    /// <inheritdoc />
    protected override Unit Execute(ShowPlayer player, SelectPlaybackZone command)
    {
        player.SelectZone(command.Zone);
        if (command.Zone is { } zone && session.Current is { } evt)
        {
            var current = settings.Load();
            var zones = new Dictionary<EventId, ZoneId>(current.ZoneByEvent) { [evt.Id] = zone };
            settings.Save(current with { ZoneByEvent = zones });
        }

        return Unit.Value;
    }
}

/// <summary>Handles <see cref="PlayMachineFavorite"/>.</summary>
/// <param name="player">The player.</param>
/// <param name="settings">Where machine favorites are kept.</param>
public sealed class PlayMachineFavoriteHandler(ShowPlayer player, IMachineSettingsStore settings)
    : PlaybackHandler<PlayMachineFavorite, Unit>(player)
{
    /// <inheritdoc />
    protected override Unit Execute(ShowPlayer player, PlayMachineFavorite command)
    {
        var favorite = settings.Load().Favorites.FirstOrDefault(f => f.Id == command.Favorite)
            ?? throw new DomainException(DomainErrorCode.NotFound, $"Favorite {command.Favorite} was not found.");
        player.PlayFavorite(favorite.Id, favorite.Title, favorite.Asset);
        return Unit.Value;
    }
}

/// <summary>Handles <see cref="SelectAudioDevice"/>.</summary>
/// <param name="player">The player.</param>
public sealed class SelectAudioDeviceHandler(ShowPlayer player) : PlaybackHandler<SelectAudioDevice, Unit>(player)
{
    /// <inheritdoc />
    protected override Unit Execute(ShowPlayer player, SelectAudioDevice command)
    {
        player.SelectDevice(command.DeviceIndex);
        return Unit.Value;
    }
}

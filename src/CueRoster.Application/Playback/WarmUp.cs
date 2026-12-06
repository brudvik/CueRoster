using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Application.Settings;
using CueRoster.Domain;

namespace CueRoster.Application.Playback;

// The warm-up area: teams that are on soon practise to their own music on a
// separate sound output, while the show goes on in the hall.

/// <summary>
/// Plays music in the warm-up area on its own output. It works like the
/// preview player (one track at a time, never the show's output), with its
/// own device, so headphones and warm-up speakers can be used at once.
/// </summary>
/// <param name="player">The player that does the work, on the warm-up output.</param>
public sealed class WarmUpPlayer(PreviewPlayer player) : IDisposable
{
    /// <summary>Gets the player on the warm-up output.</summary>
    internal PreviewPlayer Player { get; } = player;

    /// <summary>Gets what plays in the warm-up area.</summary>
    /// <returns>The status.</returns>
    public PreviewStatus GetStatus() => Player.GetStatus();

    /// <summary>Stops and releases the warm-up output.</summary>
    public void Dispose() => Player.Dispose();
}

/// <summary>Plays a track in the warm-up area, trimmed as in the show.</summary>
/// <param name="Entry">The entry.</param>
/// <param name="Track">The track.</param>
public sealed record PlayWarmUp(EntryId Entry, TrackId Track) : ICommand<Unit>;

/// <summary>Stops the warm-up music.</summary>
public sealed record StopWarmUp : ICommand<Unit>;

/// <summary>Reads what plays in the warm-up area.</summary>
public sealed record GetWarmUpStatus : IQuery<PreviewStatus>;

/// <summary>Chooses the warm-up output by name (or none), saved on this computer.</summary>
/// <param name="DeviceName">The device, or <see langword="null"/> for none.</param>
public sealed record SetWarmUpDevice(string? DeviceName) : ICommand<Unit>;

/// <summary>Handles the warm-up commands and query.</summary>
/// <param name="session">The open event.</param>
/// <param name="warmUp">The warm-up player.</param>
/// <param name="settings">This computer's settings.</param>
/// <param name="devices">Finds a device's number from its name.</param>
public sealed class WarmUpHandler(IEventSession session, WarmUpPlayer warmUp, IMachineSettingsStore settings, IAudioDevices devices) :
    ICommandHandler<PlayWarmUp, Unit>,
    ICommandHandler<StopWarmUp, Unit>,
    IQueryHandler<GetWarmUpStatus, PreviewStatus>,
    ICommandHandler<SetWarmUpDevice, Unit>
{
    /// <summary>
    /// Points the warm-up player at the saved output. It counts as chosen only
    /// when it is plugged in and is not the show's own output.
    /// </summary>
    /// <param name="warmUp">The warm-up player.</param>
    /// <param name="settings">The saved settings.</param>
    /// <param name="devices">The devices.</param>
    public static void Apply(WarmUpPlayer warmUp, MachineSettings settings, IAudioDevices devices)
    {
        ArgumentNullException.ThrowIfNull(warmUp);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(devices);
        var index = MachineSettingsHandler.ResolveDevice(devices, settings.WarmUpDevice);
        var show = MachineSettingsHandler.ResolveDevice(devices, settings.AudioDevice) ?? devices.GetDefaultPlaybackDevice();
        warmUp.Player.Configure(index, index is not null && show is not null && index != show);
    }

    /// <inheritdoc />
    public Task<Unit> HandleAsync(PlayWarmUp command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (!warmUp.Player.IsConfigured)
        {
            throw new DomainException(DomainErrorCode.WarmUpOutputNeeded, "No warm-up output is chosen.");
        }

        var evt = session.RequireCurrent();
        var entry = evt.GetEntry(command.Entry);
        var track = entry.Tracks.FirstOrDefault(t => t.Id == command.Track)
            ?? throw new DomainException(DomainErrorCode.NotFound, $"Track {command.Track} was not found.");
        warmUp.Player.Play(track.Asset, evt.GetTeam(entry.TeamId).Name, track.Start, track.End);
        return Task.FromResult(Unit.Value);
    }

    /// <inheritdoc />
    public Task<Unit> HandleAsync(StopWarmUp command, CancellationToken cancellationToken)
    {
        warmUp.Player.Stop();
        return Task.FromResult(Unit.Value);
    }

    /// <inheritdoc />
    public Task<PreviewStatus> HandleAsync(GetWarmUpStatus query, CancellationToken cancellationToken) =>
        Task.FromResult(warmUp.GetStatus());

    /// <inheritdoc />
    public Task<Unit> HandleAsync(SetWarmUpDevice command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        settings.Save(settings.Load() with { WarmUpDevice = command.DeviceName });
        Apply(warmUp, settings.Load(), devices);
        return Task.FromResult(Unit.Value);
    }
}

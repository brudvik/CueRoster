using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Application.Settings;
using CueRoster.Domain;

namespace CueRoster.Application.Playback;

/// <summary>Plays a track on the preview output, trimmed as it is in the show.</summary>
/// <param name="Entry">The entry.</param>
/// <param name="Track">The track.</param>
public sealed record PreviewTrack(EntryId Entry, TrackId Track) : ICommand<Unit>;

/// <summary>Plays part of a track's file on the preview output, for setting its start and end points.</summary>
/// <param name="Entry">The entry.</param>
/// <param name="Track">The track.</param>
/// <param name="From">Where to start in the file.</param>
/// <param name="To">Where to stop in the file, or <see langword="null"/> for its end.</param>
/// <param name="Fade">Fades it in, and what played out (a rehearsal's crossfade); <see langword="null"/> cuts.</param>
public sealed record PreviewSection(EntryId Entry, TrackId Track, TimeSpan From, TimeSpan? To, PreviewFade? Fade = null) : ICommand<Unit>;

/// <summary>Stops the preview.</summary>
public sealed record StopPreview : ICommand<Unit>;

/// <summary>Fades out what the preview plays, as a rehearsal's end fade.</summary>
/// <param name="Fade">The fade.</param>
public sealed record FadeOutPreview(PreviewFade Fade) : ICommand<Unit>;

/// <summary>Reads what the preview output plays.</summary>
public sealed record GetPreviewStatus : IQuery<PreviewStatus>;

/// <summary>Chooses the preview output by name (or none), saved on this computer.</summary>
/// <param name="DeviceName">The device, or <see langword="null"/> for none.</param>
public sealed record SetPreviewDevice(string? DeviceName) : ICommand<Unit>;

/// <summary>Handles the preview commands and query.</summary>
/// <param name="session">The open event.</param>
/// <param name="preview">The preview player.</param>
/// <param name="settings">This computer's settings.</param>
/// <param name="devices">Finds a device's number from its name.</param>
public sealed class PreviewHandler(IEventSession session, PreviewPlayer preview, IMachineSettingsStore settings, IAudioDevices devices) :
    ICommandHandler<PreviewTrack, Unit>,
    ICommandHandler<PreviewSection, Unit>,
    ICommandHandler<StopPreview, Unit>,
    ICommandHandler<FadeOutPreview, Unit>,
    IQueryHandler<GetPreviewStatus, PreviewStatus>,
    ICommandHandler<SetPreviewDevice, Unit>
{
    /// <summary>
    /// Points the preview player at the saved preview output. It counts as
    /// chosen only when it is plugged in and is not the show's own output.
    /// Devices are compared by position, not name, and "system default" is
    /// resolved to the device it means; if that is unknown, preview is refused.
    /// </summary>
    /// <param name="preview">The preview player.</param>
    /// <param name="settings">The saved settings.</param>
    /// <param name="devices">The devices.</param>
    public static void Apply(PreviewPlayer preview, MachineSettings settings, IAudioDevices devices)
    {
        ArgumentNullException.ThrowIfNull(preview);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(devices);
        var index = MachineSettingsHandler.ResolveDevice(devices, settings.PreviewDevice);
        var show = MachineSettingsHandler.ResolveDevice(devices, settings.AudioDevice) ?? devices.GetDefaultPlaybackDevice();
        var usable = index is not null && show is not null && index != show;
        preview.Configure(index, usable);
    }

    /// <inheritdoc />
    public Task<Unit> HandleAsync(PreviewTrack command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var evt = session.RequireCurrent();
        var entry = evt.GetEntry(command.Entry);
        var track = entry.Tracks.FirstOrDefault(t => t.Id == command.Track)
            ?? throw new DomainException(DomainErrorCode.NotFound, $"Track {command.Track} was not found.");
        preview.Play(track.Asset, $"{evt.GetTeam(entry.TeamId).Name} · {track.Title}", track.Start, track.End);
        return Task.FromResult(Unit.Value);
    }

    /// <inheritdoc />
    public Task<Unit> HandleAsync(PreviewSection command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var evt = session.RequireCurrent();
        var entry = evt.GetEntry(command.Entry);
        var track = entry.Tracks.FirstOrDefault(t => t.Id == command.Track)
            ?? throw new DomainException(DomainErrorCode.NotFound, $"Track {command.Track} was not found.");
        var from = TimeSpan.FromTicks(Math.Clamp(command.From.Ticks, 0, track.Asset.Duration.Ticks));
        preview.Play(track.Asset, $"{evt.GetTeam(entry.TeamId).Name} · {track.Title}", from, command.To, command.Fade);
        return Task.FromResult(Unit.Value);
    }

    /// <inheritdoc />
    public Task<Unit> HandleAsync(StopPreview command, CancellationToken cancellationToken)
    {
        preview.Stop();
        return Task.FromResult(Unit.Value);
    }

    /// <inheritdoc />
    public Task<Unit> HandleAsync(FadeOutPreview command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        preview.FadeOut(command.Fade);
        return Task.FromResult(Unit.Value);
    }

    /// <inheritdoc />
    public Task<PreviewStatus> HandleAsync(GetPreviewStatus query, CancellationToken cancellationToken) =>
        Task.FromResult(preview.GetStatus());

    /// <inheritdoc />
    public Task<Unit> HandleAsync(SetPreviewDevice command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var updated = settings.Load() with { PreviewDevice = command.DeviceName };
        settings.Save(updated);
        Apply(preview, updated, devices);
        return Task.FromResult(Unit.Value);
    }
}

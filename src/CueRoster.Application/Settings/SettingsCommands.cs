using CueRoster.Application.Messaging;
using CueRoster.Application.Playback;
using CueRoster.Domain;
using CueRoster.Domain.Music;

namespace CueRoster.Application.Settings;

// Commands that change this computer's settings. They are not IEventChange:
// nothing here belongs to the event or its change log.

/// <summary>Reads this computer's settings.</summary>
public sealed record GetMachineSettings : IQuery<MachineSettings>;

/// <summary>Sets the UI language ("en", "nb" or <see langword="null"/> for the system); used from the next start.</summary>
/// <param name="Language">The language.</param>
public sealed record SetLanguage(string? Language) : ICommand<Unit>;

/// <summary>Remembers light or dark mode ("light", "dark" or <see langword="null"/> for the system).</summary>
/// <param name="Theme">The mode.</param>
public sealed record SetThemePreference(string? Theme) : ICommand<Unit>;

/// <summary>Chooses the sound output by name and switches the player to it at once.</summary>
/// <param name="DeviceName">The device's name, or <see langword="null"/> for the system default.</param>
public sealed record SetAudioDevice(string? DeviceName) : ICommand<Unit>;

/// <summary>Remembers the operator's name on this computer, to offer it next time.</summary>
/// <param name="Name">The name.</param>
public sealed record SetOperatorNamePreference(string Name) : ICommand<Unit>;

/// <summary>Turns playing at a common loudness on or off; the player follows at once.</summary>
/// <param name="Enabled">Whether to normalise.</param>
public sealed record SetNormalizeLoudness(bool Enabled) : ICommand<Unit>;

/// <summary>Turns the presenter-clicker keys (Page Down = GO, Page Up = back) on or off.</summary>
/// <param name="Enabled">Whether the keys work.</param>
public sealed record SetPresenterKeys(bool Enabled) : ICommand<Unit>;

/// <summary>Turns sharing this computer's hall screen on the local network on or off.</summary>
/// <param name="Enabled">Whether to share.</param>
public sealed record SetShareLiveStatus(bool Enabled) : ICommand<Unit>;

/// <summary>Shows or hides the advanced features on this computer.</summary>
/// <param name="Enabled">Whether they are shown.</param>
public sealed record SetShowAdvanced(bool Enabled) : ICommand<Unit>;

/// <summary>Adds a favorite to this computer.</summary>
/// <param name="Title">The title.</param>
/// <param name="Asset">The music, already imported.</param>
public sealed record AddMachineFavorite(string Title, AudioAsset Asset) : ICommand<FavoriteId>;

/// <summary>Renames a favorite of this computer.</summary>
/// <param name="Favorite">The favorite.</param>
/// <param name="Title">The new title.</param>
public sealed record RenameMachineFavorite(FavoriteId Favorite, string Title) : ICommand<Unit>;

/// <summary>Removes a favorite from this computer.</summary>
/// <param name="Favorite">The favorite.</param>
public sealed record RemoveMachineFavorite(FavoriteId Favorite) : ICommand<Unit>;

/// <summary>Handles the settings commands and query; each change is saved at once.</summary>
/// <param name="store">Where the settings are kept.</param>
/// <param name="devices">Finds a sound output's number from its name.</param>
/// <param name="player">Switched to a new sound output.</param>
/// <param name="preview">Checked again when the show's output changes.</param>
/// <param name="warmUp">Checked again when the show's output changes.</param>
public sealed class MachineSettingsHandler(
    IMachineSettingsStore store, IAudioDevices devices, ShowPlayer player, PreviewPlayer preview, WarmUpPlayer warmUp) :
    IQueryHandler<GetMachineSettings, MachineSettings>,
    ICommandHandler<SetLanguage, Unit>,
    ICommandHandler<SetThemePreference, Unit>,
    ICommandHandler<SetAudioDevice, Unit>,
    ICommandHandler<SetOperatorNamePreference, Unit>,
    ICommandHandler<SetNormalizeLoudness, Unit>,
    ICommandHandler<SetPresenterKeys, Unit>,
    ICommandHandler<SetShareLiveStatus, Unit>,
    ICommandHandler<SetShowAdvanced, Unit>,
    ICommandHandler<AddMachineFavorite, FavoriteId>,
    ICommandHandler<RenameMachineFavorite, Unit>,
    ICommandHandler<RemoveMachineFavorite, Unit>
{
    /// <inheritdoc />
    public Task<MachineSettings> HandleAsync(GetMachineSettings query, CancellationToken cancellationToken) =>
        Task.FromResult(store.Load());

    /// <inheritdoc />
    public Task<Unit> HandleAsync(SetLanguage command, CancellationToken cancellationToken) =>
        Update(s => s with { Language = command?.Language });

    /// <inheritdoc />
    public Task<Unit> HandleAsync(SetThemePreference command, CancellationToken cancellationToken) =>
        Update(s => s with { Theme = command?.Theme });

    /// <inheritdoc />
    public Task<Unit> HandleAsync(SetAudioDevice command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        player.SelectDevice(command.DeviceName);
        var result = Update(s => s with { AudioDevice = command.DeviceName });

        // The preview output must stay different from the show's.
        PreviewHandler.Apply(preview, store.Load(), devices);
        WarmUpHandler.Apply(warmUp, store.Load(), devices);
        return result;
    }

    /// <inheritdoc />
    public Task<Unit> HandleAsync(SetOperatorNamePreference command, CancellationToken cancellationToken) =>
        Update(s => s with { OperatorName = command?.Name });

    /// <inheritdoc />
    public Task<Unit> HandleAsync(SetPresenterKeys command, CancellationToken cancellationToken) =>
        Update(s => s with { PresenterKeys = command?.Enabled ?? false });

    /// <inheritdoc />
    public Task<Unit> HandleAsync(SetShareLiveStatus command, CancellationToken cancellationToken) =>
        Update(s => s with { ShareLiveStatus = command?.Enabled ?? false });

    /// <inheritdoc />
    public Task<Unit> HandleAsync(SetShowAdvanced command, CancellationToken cancellationToken) =>
        Update(s => s with { ShowAdvanced = command?.Enabled ?? false });

    /// <inheritdoc />
    public Task<Unit> HandleAsync(SetNormalizeLoudness command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        player.NormalizeLoudness = command.Enabled;
        return Update(s => s with { NormalizeLoudness = command.Enabled });
    }

    /// <inheritdoc />
    public async Task<FavoriteId> HandleAsync(AddMachineFavorite command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var favorite = new MachineFavorite(FavoriteId.New(), Guard.Name(command.Title, "Favorite"), command.Asset);
        await Update(s => s with { Favorites = [.. s.Favorites, favorite] }).ConfigureAwait(false);
        return favorite.Id;
    }

    /// <inheritdoc />
    public Task<Unit> HandleAsync(RenameMachineFavorite command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var title = Guard.Name(command.Title, "Favorite");
        return Update(s => s with
        {
            Favorites = [.. s.Favorites.Select(f => f.Id == command.Favorite ? f with { Title = title } : f)],
        });
    }

    /// <inheritdoc />
    public Task<Unit> HandleAsync(RemoveMachineFavorite command, CancellationToken cancellationToken) =>
        Update(s => s with { Favorites = [.. s.Favorites.Where(f => f.Id != command?.Favorite)] });

    /// <summary>
    /// Finds the number of the device called <paramref name="name"/>; the
    /// system default when it is <see langword="null"/> or no longer present.
    /// </summary>
    /// <param name="devices">The device list.</param>
    /// <param name="name">The device name.</param>
    /// <returns>The device number, or <see langword="null"/> for the default.</returns>
    public static int? ResolveDevice(IAudioDevices devices, string? name)
    {
        ArgumentNullException.ThrowIfNull(devices);
        if (name is null)
        {
            return null;
        }

        var index = devices.GetPlaybackDevices().ToList().IndexOf(name);
        return index >= 0 ? index : null;
    }

    private Task<Unit> Update(Func<MachineSettings, MachineSettings> change)
    {
        store.Save(change(store.Load()));
        return Task.FromResult(Unit.Value);
    }
}

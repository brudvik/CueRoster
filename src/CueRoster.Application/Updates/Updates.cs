using CueRoster.Application.Messaging;
using CueRoster.Application.Settings;

namespace CueRoster.Application.Updates;

/// <summary>What a look for a new version found.</summary>
public enum UpdateState
{
    /// <summary>CueRoster was not installed with the installer (run from a build folder), so it cannot update itself.</summary>
    NotInstalled,

    /// <summary>The newest version is the one running.</summary>
    UpToDate,

    /// <summary>A newer version is downloaded and is used from the next start.</summary>
    Ready,

    /// <summary>The releases could not be reached, or the download failed.</summary>
    Failed,
}

/// <summary>The outcome of looking for a new version.</summary>
/// <param name="State">What was found.</param>
/// <param name="Version">The new version when <see cref="UpdateState.Ready"/>, such as "0.2.0".</param>
public sealed record UpdateCheck(UpdateState State, string? Version = null);

/// <summary>
/// Installs new versions from the project's GitHub releases. A downloaded
/// version is put in place when CueRoster starts again, never while it runs:
/// music must not stop because an update arrived.
/// </summary>
public interface IAppUpdater
{
    /// <summary>Gets the version downloaded and waiting for the next start, or <see langword="null"/>.</summary>
    string? ReadyVersion { get; }

    /// <summary>Looks for a newer version and downloads it. Fails silently, except in the result.</summary>
    /// <param name="cancellationToken">Stops the download.</param>
    /// <returns>What was found.</returns>
    Task<UpdateCheck> CheckAndDownloadAsync(CancellationToken cancellationToken);

    /// <summary>Puts the waiting version in place once this process has ended, and starts CueRoster again.</summary>
    void ApplyAfterExit();
}

/// <summary>Looks for a new version and downloads it.</summary>
/// <param name="Automatic">
/// Whether it is the look at start or once a day, which the operator can turn
/// off; a look the operator asked for always runs.
/// </param>
public sealed record CheckForUpdates(bool Automatic) : ICommand<UpdateCheck>;

/// <summary>Restarts into the downloaded version once CueRoster is closed.</summary>
public sealed record ApplyUpdateOnExit : ICommand<Unit>;

/// <summary>Turns the automatic look for new versions on or off.</summary>
/// <param name="Enabled">Whether to look.</param>
public sealed record SetCheckForUpdates(bool Enabled) : ICommand<Unit>;

/// <summary>Handles the update commands.</summary>
/// <param name="updater">The updater.</param>
/// <param name="settings">This computer's settings.</param>
public sealed class UpdateHandler(IAppUpdater updater, IMachineSettingsStore settings) :
    ICommandHandler<CheckForUpdates, UpdateCheck>,
    ICommandHandler<ApplyUpdateOnExit, Unit>,
    ICommandHandler<SetCheckForUpdates, Unit>
{
    /// <inheritdoc />
    /// <returns>What was found; <see cref="UpdateState.UpToDate"/> without looking when automatic looks are off.</returns>
    public Task<UpdateCheck> HandleAsync(CheckForUpdates command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        return command.Automatic && !settings.Load().CheckForUpdates
            ? Task.FromResult(new UpdateCheck(UpdateState.UpToDate))
            : updater.CheckAndDownloadAsync(cancellationToken);
    }

    /// <inheritdoc />
    public Task<Unit> HandleAsync(ApplyUpdateOnExit command, CancellationToken cancellationToken)
    {
        updater.ApplyAfterExit();
        return Task.FromResult(Unit.Value);
    }

    /// <inheritdoc />
    public Task<Unit> HandleAsync(SetCheckForUpdates command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        settings.Save(settings.Load() with { CheckForUpdates = command.Enabled });
        return Task.FromResult(Unit.Value);
    }
}

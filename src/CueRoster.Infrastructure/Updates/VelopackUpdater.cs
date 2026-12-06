using System.Reflection;
using CueRoster.Application.Updates;
using Velopack;
using Velopack.Sources;

namespace CueRoster.Infrastructure.Updates;

/// <summary>
/// Installs new versions with Velopack from the GitHub releases of
/// <see cref="Repository"/>. Only that repository's release lists and
/// packages are downloaded, and each package is checked against the SHA-256
/// in its list. Nothing about the user, the computer or the event is sent.
/// </summary>
/// <remarks>
/// A test version (such as 0.1.0-alpha) is offered test versions too; a
/// release is offered releases only.
/// </remarks>
public sealed class VelopackUpdater : IAppUpdater, IDisposable
{
    /// <summary>The repository whose releases are read.</summary>
    public const string Repository = "https://github.com/brudvik/CueRoster";

    /// <summary>
    /// Names a folder to read updates from instead of GitHub, to try a release
    /// on this computer before it is published.
    /// </summary>
    public const string SourceVariable = "CUEROSTER_UPDATE_SOURCE";

    private readonly UpdateManager? _manager;

    // The look at start and a look the operator asks for may meet.
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Prepares the updater; a build run from its folder (development) cannot update.</summary>
    public VelopackUpdater()
    {
        try
        {
            var local = Environment.GetEnvironmentVariable(SourceVariable);
            // Every project shares the version in Directory.Build.props.
            var version = typeof(VelopackUpdater).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            var prerelease = version?.Split('+')[0].Contains('-', StringComparison.Ordinal) ?? false;
            var manager = string.IsNullOrWhiteSpace(local)
                ? new UpdateManager(new GithubSource(Repository, accessToken: null, prerelease))
                : new UpdateManager(local);
            _manager = manager.IsInstalled ? manager : null;
        }
#pragma warning disable CA1031 // Velopack could not read its files next to the program: run on without updates.
        catch (Exception)
#pragma warning restore CA1031
        {
            _manager = null;
        }
    }

    /// <inheritdoc />
    public string? ReadyVersion => _manager?.UpdatePendingRestart?.Version.ToString();

    /// <inheritdoc />
    public async Task<UpdateCheck> CheckAndDownloadAsync(CancellationToken cancellationToken)
    {
        if (_manager is null)
        {
            return new UpdateCheck(UpdateState.NotInstalled);
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (ReadyVersion is { } waiting)
            {
                return new UpdateCheck(UpdateState.Ready, waiting);
            }

            if (await _manager.CheckForUpdatesAsync().ConfigureAwait(false) is not { } update)
            {
                return new UpdateCheck(UpdateState.UpToDate);
            }

            await _manager.DownloadUpdatesAsync(update, progress: null, cancelToken: cancellationToken).ConfigureAwait(false);
            return new UpdateCheck(UpdateState.Ready, update.TargetFullRelease.Version.ToString());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // Offline, GitHub busy, a broken download: the next look tries again.
        catch (Exception)
#pragma warning restore CA1031
        {
            return new UpdateCheck(UpdateState.Failed);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <inheritdoc />
    public void ApplyAfterExit()
    {
        if (_manager?.UpdatePendingRestart is { } pending)
        {
            _manager.WaitExitThenApplyUpdates(pending, silent: false, restart: true);
        }
    }

    /// <summary>Releases the lock.</summary>
    public void Dispose() => _gate.Dispose();
}

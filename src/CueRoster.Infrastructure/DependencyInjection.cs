using CueRoster.Application.Branding;
using CueRoster.Application.Persistence;
using CueRoster.Infrastructure.Documents;
using CueRoster.Infrastructure.Import;
using CueRoster.Infrastructure.Media;
using CueRoster.Infrastructure.Reports;
using CueRoster.Application.Reports;
using CueRoster.Application.Import;
using CueRoster.Infrastructure.Settings;
using CueRoster.Application.Settings;
using CueRoster.Application.Display;
using CueRoster.Infrastructure.Network;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CueRoster.Infrastructure;

/// <summary>Registers the infrastructure layer with a dependency injection container.</summary>
public static class DependencyInjection
{
    /// <summary>Adds the media store, the <c>.cueroster</c> document store and this computer's settings.</summary>
    /// <param name="services">The container to add to.</param>
    /// <param name="mediaRoot">
    /// The folder for music files, or <see langword="null"/> for
    /// <see cref="FileMediaStore.DefaultRoot"/>. Tests pass a temporary folder.
    /// </param>
    /// <param name="settingsPath">
    /// The settings file, or <see langword="null"/> for
    /// <see cref="JsonMachineSettingsStore.DefaultPath"/>. Tests pass a temporary file.
    /// </param>
    /// <param name="recoveryRoot">
    /// The folder for recovery points, or <see langword="null"/> for
    /// <see cref="JsonRecoveryStore.DefaultRoot"/>. Tests pass a temporary folder.
    /// </param>
    /// <returns>The same container, for chaining.</returns>
    public static IServiceCollection AddCueRosterInfrastructure(
        this IServiceCollection services, string? mediaRoot = null, string? settingsPath = null, string? recoveryRoot = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IMediaStore>(_ => new FileMediaStore(mediaRoot ?? FileMediaStore.DefaultRoot));
        services.AddSingleton<IEventDocumentStore, ZipEventDocumentStore>();
        services.AddSingleton<IEntrySheetReader, EntrySheetReader>();
        services.AddSingleton<IReportWriter, ReportWriter>();
        services.AddSingleton<ILogoReader, LogoReader>();
        services.AddSingleton<IRecoveryStore>(_ =>
            new JsonRecoveryStore(recoveryRoot ?? JsonRecoveryStore.DefaultRoot));
        services.AddSingleton<ILiveStatusChannel, UdpLiveStatusChannel>();
        services.AddSingleton<Application.Playback.IShowSignalOutput, Outputs.OscOutput>();
        services.TryAddSingleton<Application.Updates.IAppUpdater, Updates.VelopackUpdater>();
        services.AddSingleton<IMachineSettingsStore>(_ =>
            new JsonMachineSettingsStore(settingsPath ?? JsonMachineSettingsStore.DefaultPath));
        services.AddSingleton<INameMemoryStore>(_ =>
            new JsonNameMemoryStore(JsonNameMemoryStore.NextTo(settingsPath ?? JsonMachineSettingsStore.DefaultPath)));
        return services;
    }
}

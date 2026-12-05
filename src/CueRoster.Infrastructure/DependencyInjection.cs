using CueRoster.Application.Persistence;
using CueRoster.Infrastructure.Documents;
using CueRoster.Infrastructure.Media;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CueRoster.Infrastructure;

/// <summary>Registers the infrastructure layer with a dependency injection container.</summary>
public static class DependencyInjection
{
    /// <summary>Adds the media store and the <c>.cueroster</c> document store.</summary>
    /// <param name="services">The container to add to.</param>
    /// <param name="mediaRoot">
    /// The folder for music files, or <see langword="null"/> for
    /// <see cref="FileMediaStore.DefaultRoot"/>. Tests pass a temporary folder.
    /// </param>
    /// <returns>The same container, for chaining.</returns>
    public static IServiceCollection AddCueRosterInfrastructure(this IServiceCollection services, string? mediaRoot = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<IMediaStore>(_ => new FileMediaStore(mediaRoot ?? FileMediaStore.DefaultRoot));
        services.AddSingleton<IEventDocumentStore, ZipEventDocumentStore>();
        return services;
    }
}

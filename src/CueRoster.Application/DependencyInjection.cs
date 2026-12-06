using System.Reflection;
using CueRoster.Application.Auditing;
using CueRoster.Application.Messaging;
using CueRoster.Application.Playback;
using CueRoster.Application.Session;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CueRoster.Application;

/// <summary>
/// Registers the application layer with a dependency injection container.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Adds the <see cref="IDispatcher"/>, the event session, the change-log
    /// pipeline step and every command and query handler found in the
    /// Application assembly.
    /// </summary>
    /// <remarks>
    /// <see cref="TimeProvider"/> is only added if none is registered, so tests
    /// can register a fixed clock first.
    /// </remarks>
    /// <param name="services">The container to add to.</param>
    /// <returns>The same container, for chaining.</returns>
    public static IServiceCollection AddCueRosterApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IDispatcher, Dispatcher>();
        services.AddSingleton<IEventSession, EventSession>();
        services.TryAddSingleton(TimeProvider.System);
        // Behaviors run in registration order, outermost first: the lock
        // refuses before anything happens; undo snapshots before the change;
        // the log is written after it succeeded.
        services.AddSingleton<UndoHistory>();
        services.AddTransient(typeof(ICommandBehavior<,>), typeof(SetupLockBehavior<,>));
        services.AddTransient(typeof(ICommandBehavior<,>), typeof(UndoBehavior<,>));
        services.AddTransient(typeof(ICommandBehavior<,>), typeof(ChangeLogBehavior<,>));

        // The player is a singleton: there is one sound device and one show.
        // It needs IMediaStore and IAudioOutputFactory from the outer layers.
        services.AddSingleton<ShowPlayer>();
        services.AddSingleton<PlaybackTicker>();

        // Show signals go to every registered IShowSignalOutput (OSC from
        // Infrastructure, MIDI and timecode from Audio), set up per computer.
        services.AddSingleton<ShowSignalRelay>();
        services.AddSingleton<Outputs.ShowOutputConfig>();
        services.AddSingleton<PreviewPlayer>();
        services.AddSingleton<WaveformCache>();
        services.AddSingleton(sp => new WarmUpPlayer(new PreviewPlayer(
            sp.GetRequiredService<IEventSession>(), sp.GetRequiredService<Persistence.IMediaStore>(), sp.GetRequiredService<IAudioOutputFactory>(),
            sp.GetRequiredService<TimeProvider>())));
        return services.AddHandlersFrom(ApplicationAssembly.Assembly);
    }

    /// <summary>
    /// Registers every non-abstract class in <paramref name="assembly"/> that
    /// implements <see cref="ICommandHandler{TCommand, TResult}"/> or
    /// <see cref="IQueryHandler{TQuery, TResult}"/>.
    /// </summary>
    /// <remarks>
    /// Handlers are registered as transient: they are cheap to create and
    /// should not keep state between calls.
    /// </remarks>
    /// <param name="services">The container to add to.</param>
    /// <param name="assembly">The assembly to scan.</param>
    /// <returns>The same container, for chaining.</returns>
    public static IServiceCollection AddHandlersFrom(this IServiceCollection services, Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assembly);

        var handlerTypes = assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false });

        foreach (var type in handlerTypes)
        {
            foreach (var contract in type.GetInterfaces().Where(IsHandlerContract))
            {
                services.AddTransient(contract, type);
            }
        }

        return services;
    }

    /// <summary>True for closed <c>ICommandHandler&lt;,&gt;</c> and <c>IQueryHandler&lt;,&gt;</c> interfaces.</summary>
    private static bool IsHandlerContract(Type contract)
    {
        if (!contract.IsGenericType)
        {
            return false;
        }

        var definition = contract.GetGenericTypeDefinition();
        return definition == typeof(ICommandHandler<,>) || definition == typeof(IQueryHandler<,>);
    }
}

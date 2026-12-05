using System.Reflection;
using CueRoster.Application.Messaging;
using Microsoft.Extensions.DependencyInjection;

namespace CueRoster.Application;

/// <summary>
/// Registers the application layer with a dependency injection container.
/// </summary>
public static class DependencyInjection
{
    /// <summary>
    /// Adds the <see cref="IDispatcher"/> and every command and query handler
    /// found in the Application assembly.
    /// </summary>
    /// <param name="services">The container to add to.</param>
    /// <returns>The same container, for chaining.</returns>
    public static IServiceCollection AddCueRosterApplication(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IDispatcher, Dispatcher>();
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

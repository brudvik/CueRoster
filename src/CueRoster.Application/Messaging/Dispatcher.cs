using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;

namespace CueRoster.Application.Messaging;

/// <summary>
/// Default <see cref="IDispatcher"/>: resolves handlers from the dependency
/// injection container and runs them.
/// </summary>
/// <remarks>
/// <para>
/// The caller only knows the command as <c>ICommand&lt;TResult&gt;</c>, but the
/// handler is registered for the concrete command type. Bridging the two needs
/// the runtime type, so for each concrete type a small typed invoker is built
/// once with reflection and cached. Every later call is a dictionary lookup and
/// a normal, strongly typed method call.
/// </para>
/// <para>
/// This replaces a third-party mediator library on purpose: the project keeps
/// full control and avoids licence changes in dependencies.
/// </para>
/// </remarks>
/// <param name="services">The provider handlers are resolved from.</param>
public sealed class Dispatcher(IServiceProvider services) : IDispatcher
{
    // One invoker per concrete request type, shared by all dispatcher instances.
    private static readonly ConcurrentDictionary<Type, object> Invokers = new();

    /// <inheritdoc />
    public Task<TResult> SendAsync<TResult>(ICommand<TResult> command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var invoker = (IInvoker<TResult>)Invokers.GetOrAdd(
            command.GetType(),
            static type => Activator.CreateInstance(
                typeof(CommandInvoker<,>).MakeGenericType(type, typeof(TResult)))!);

        return invoker.InvokeAsync(services, command, cancellationToken);
    }

    /// <inheritdoc />
    public Task<TResult> QueryAsync<TResult>(IQuery<TResult> query, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        var invoker = (IInvoker<TResult>)Invokers.GetOrAdd(
            query.GetType(),
            static type => Activator.CreateInstance(
                typeof(QueryInvoker<,>).MakeGenericType(type, typeof(TResult)))!);

        return invoker.InvokeAsync(services, query, cancellationToken);
    }

    /// <summary>Calls the right handler for one concrete request type.</summary>
    private interface IInvoker<TResult>
    {
        Task<TResult> InvokeAsync(IServiceProvider services, object request, CancellationToken cancellationToken);
    }

    /// <summary>
    /// Typed bridge from a command to its <see cref="ICommandHandler{TCommand, TResult}"/>,
    /// wrapped in every registered <see cref="ICommandBehavior{TCommand, TResult}"/>.
    /// </summary>
    private sealed class CommandInvoker<TCommand, TResult> : IInvoker<TResult>
        where TCommand : ICommand<TResult>
    {
        public Task<TResult> InvokeAsync(IServiceProvider services, object request, CancellationToken cancellationToken)
        {
            var handler = services.GetService<ICommandHandler<TCommand, TResult>>()
                ?? throw MissingHandler(typeof(TCommand));
            var command = (TCommand)request;

            // Build the pipeline from the inside out: the handler is the core,
            // and each behavior wraps what is inside it. Reversing the list makes
            // the first registered behavior the outermost one.
            Func<Task<TResult>> pipeline = () => handler.HandleAsync(command, cancellationToken);
            foreach (var behavior in services.GetServices<ICommandBehavior<TCommand, TResult>>().Reverse())
            {
                var inner = pipeline;
                pipeline = () => behavior.HandleAsync(command, inner, cancellationToken);
            }

            return pipeline();
        }
    }

    /// <summary>Typed bridge from a query to its <see cref="IQueryHandler{TQuery, TResult}"/>.</summary>
    private sealed class QueryInvoker<TQuery, TResult> : IInvoker<TResult>
        where TQuery : IQuery<TResult>
    {
        public Task<TResult> InvokeAsync(IServiceProvider services, object request, CancellationToken cancellationToken)
        {
            var handler = services.GetService<IQueryHandler<TQuery, TResult>>()
                ?? throw MissingHandler(typeof(TQuery));
            return handler.HandleAsync((TQuery)request, cancellationToken);
        }
    }

    /// <summary>Builds the error thrown when a request has no registered handler.</summary>
    private static InvalidOperationException MissingHandler(Type requestType) =>
        new($"No handler is registered for '{requestType.FullName}'. " +
            "Register it with AddHandlersFrom(assembly) or add it to the container directly.");
}

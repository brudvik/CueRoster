using CueRoster.Application;
using CueRoster.Application.Messaging;
using Microsoft.Extensions.DependencyInjection;

namespace CueRoster.Application.Tests.Messaging;

/// <summary>Verifies that the dispatcher finds and runs the right handlers.</summary>
public sealed class DispatcherTests
{
    // Small test requests and handlers. They live in the test assembly, so
    // registering them also exercises AddHandlersFrom(assembly).
    public sealed record Sum(int A, int B) : ICommand<int>;

    public sealed record Echo(string Text) : IQuery<string>;

    public sealed record Unhandled : ICommand<Unit>;

    public sealed class SumHandler : ICommandHandler<Sum, int>
    {
        public Task<int> HandleAsync(Sum command, CancellationToken cancellationToken) =>
            Task.FromResult(command.A + command.B);
    }

    public sealed class EchoHandler : IQueryHandler<Echo, string>
    {
        public Task<string> HandleAsync(Echo query, CancellationToken cancellationToken) =>
            Task.FromResult(query.Text);
    }

    private static IDispatcher CreateDispatcher() =>
        new ServiceCollection()
            .AddCueRosterApplication()
            .AddHandlersFrom(typeof(DispatcherTests).Assembly)
            .BuildServiceProvider()
            .GetRequiredService<IDispatcher>();

    [Fact]
    public async Task SendAsync_runs_the_command_handler_and_returns_its_result()
    {
        var dispatcher = CreateDispatcher();

        var result = await dispatcher.SendAsync(new Sum(2, 3));

        Assert.Equal(5, result);
    }

    [Fact]
    public async Task QueryAsync_runs_the_query_handler_and_returns_its_result()
    {
        var dispatcher = CreateDispatcher();

        var result = await dispatcher.QueryAsync(new Echo("Nordlys Drill"));

        Assert.Equal("Nordlys Drill", result);
    }

    [Fact]
    public async Task Repeated_calls_reuse_the_cached_invoker_and_still_work()
    {
        var dispatcher = CreateDispatcher();

        await dispatcher.SendAsync(new Sum(1, 1));
        var second = await dispatcher.SendAsync(new Sum(10, 20));

        Assert.Equal(30, second);
    }

    [Fact]
    public async Task SendAsync_without_a_handler_throws_with_the_command_name()
    {
        var dispatcher = CreateDispatcher();

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => dispatcher.SendAsync(new Unhandled()));

        Assert.Contains(nameof(Unhandled), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendAsync_with_null_throws_ArgumentNullException()
    {
        var dispatcher = CreateDispatcher();

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => dispatcher.SendAsync<int>(null!));
    }
}

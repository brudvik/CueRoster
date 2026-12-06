using Avalonia.Threading;
using CueRoster.Application.Display;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

/// <summary>
/// Announces this computer's hall screen on the local network once a second,
/// while the operator has sharing turned on.
/// </summary>
/// <remarks>
/// Runs on the UI thread, like everything that reads the event; the query is
/// a small snapshot and sending a packet does not block.
/// </remarks>
public sealed class LiveStatusSharer : IDisposable
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    private readonly UiContext _context;
    private readonly ILiveStatusChannel _channel;
    private readonly Func<bool> _enabled;
    private readonly DispatcherTimer _timer;

    /// <summary>Creates the sharer and starts its timer.</summary>
    /// <param name="context">Dispatcher.</param>
    /// <param name="channel">The network channel.</param>
    /// <param name="enabled">Whether sharing is turned on right now.</param>
    public LiveStatusSharer(UiContext context, ILiveStatusChannel channel, Func<bool> enabled)
    {
        _context = context;
        _channel = channel;
        _enabled = enabled;
        _timer = new DispatcherTimer(Interval, DispatcherPriority.Background, async (_, _) => await ShareAsync().ConfigureAwait(true));
        _timer.Start();
    }

    /// <summary>Stops sharing.</summary>
    public void Dispose() => _timer.Stop();

    private async Task ShareAsync()
    {
        if (_enabled() && await _context.Query(new GetHallDisplay()).ConfigureAwait(true) is { } display)
        {
            _channel.Publish(display);
        }
    }
}

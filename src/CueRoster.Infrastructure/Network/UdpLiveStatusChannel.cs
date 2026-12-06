using System.Net;
using System.Net.Sockets;
using CueRoster.Application.Display;

namespace CueRoster.Infrastructure.Network;

/// <summary>
/// <see cref="ILiveStatusChannel"/> over UDP multicast on the local network:
/// no server, no setup, and nothing leaves the local network (time-to-live 1).
/// </summary>
/// <remarks>
/// A computer sends only when the operator has turned sharing on, and listens
/// only while a hall screen is open. 239.255.0.0/16 is the multicast range
/// meant for use inside one organisation.
/// </remarks>
/// <param name="time">The clock, for forgetting computers that went quiet.</param>
public sealed class UdpLiveStatusChannel(TimeProvider time) : ILiveStatusChannel, IDisposable
{
    /// <summary>The multicast group.</summary>
    public static readonly IPAddress Group = IPAddress.Parse("239.255.67.82");

    /// <summary>The UDP port.</summary>
    public const int Port = 47821;

    /// <summary>A computer not heard from for this long is dropped from the list.</summary>
    public static readonly TimeSpan Expiry = TimeSpan.FromSeconds(10);

    private readonly Guid _sender = Guid.NewGuid();
    private readonly object _gate = new();
    private readonly Dictionary<(Guid Sender, Guid Zone), ReceivedDisplay> _heard = [];
    private UdpClient? _send;
    private UdpClient? _receive;
    private CancellationTokenSource? _stop;
    private int _listeners;

    /// <inheritdoc />
    public IReadOnlyList<ReceivedDisplay> Received
    {
        get
        {
            lock (_gate)
            {
                var cutoff = time.GetUtcNow() - Expiry;
                foreach (var key in _heard.Where(h => h.Value.At < cutoff).Select(h => h.Key).ToList())
                {
                    _heard.Remove(key);
                }

                return [.. _heard.Values.OrderBy(h => h.Display.HallName).ThenBy(h => h.Display.ZoneName)];
            }
        }
    }

    /// <inheritdoc />
    public void Publish(HallDisplay display)
    {
        ArgumentNullException.ThrowIfNull(display);
        if (LiveStatusMessage.Write(_sender, display) is not { } bytes)
        {
            return;
        }

        try
        {
            lock (_gate)
            {
                _send ??= CreateSender();
                _send.Send(bytes, bytes.Length, new IPEndPoint(Group, Port));
            }
        }
        catch (SocketException)
        {
            // No network (or no multicast) right now: try again next time.
            DropSender();
        }
    }

    /// <inheritdoc />
    public void Listen()
    {
        lock (_gate)
        {
            if (_listeners++ > 0)
            {
                return;
            }

            try
            {
                var client = new UdpClient(AddressFamily.InterNetwork);
                client.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                client.Client.Bind(new IPEndPoint(IPAddress.Any, Port));
                client.JoinMulticastGroup(Group);
                _receive = client;
                _stop = new CancellationTokenSource();
                _ = ReceiveLoopAsync(client, _stop.Token);
            }
            catch (SocketException)
            {
                // Port taken or no network: the screen shows this computer only.
                _receive?.Dispose();
                _receive = null;
            }
        }
    }

    /// <inheritdoc />
    public void StopListening()
    {
        lock (_gate)
        {
            if (_listeners == 0 || --_listeners > 0)
            {
                return;
            }

            _stop?.Cancel();
            _stop?.Dispose();
            _stop = null;
            _receive?.Dispose();
            _receive = null;
            _heard.Clear();
        }
    }

    /// <summary>Stops sending and listening.</summary>
    public void Dispose()
    {
        lock (_gate)
        {
            _listeners = Math.Min(_listeners, 1);
        }

        StopListening();
        DropSender();
    }

    private async Task ReceiveLoopAsync(UdpClient client, CancellationToken stop)
    {
        while (!stop.IsCancellationRequested)
        {
            UdpReceiveResult packet;
            try
            {
                packet = await client.ReceiveAsync(stop).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }

            if (LiveStatusMessage.Read(packet.Buffer) is { } message && message.Sender != _sender)
            {
                lock (_gate)
                {
                    // A flood of fake zones must not grow the list without end.
                    if (_heard.Count < 64 || _heard.ContainsKey((message.Sender, message.Display.Zone)))
                    {
                        _heard[(message.Sender, message.Display.Zone)] = new ReceivedDisplay(message.Sender, message.Display, time.GetUtcNow());
                    }
                }
            }
        }
    }

    private static UdpClient CreateSender()
    {
        var client = new UdpClient(AddressFamily.InterNetwork);
        client.Client.SetSocketOption(SocketOptionLevel.IP, SocketOptionName.MulticastTimeToLive, 1);
        client.MulticastLoopback = true;   // a hall screen on the same computer hears it too
        return client;
    }

    private void DropSender()
    {
        lock (_gate)
        {
            _send?.Dispose();
            _send = null;
        }
    }
}

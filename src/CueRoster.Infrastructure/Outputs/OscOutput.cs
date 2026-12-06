using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using CueRoster.Application.Outputs;
using CueRoster.Application.Playback;

namespace CueRoster.Infrastructure.Outputs;

/// <summary>
/// Sends show signals as OSC over UDP to each receiver set up on this
/// computer. Every message has the same seven arguments, so a receiver can
/// pick them by position: zone, computer, team, track, label, value and
/// duration in seconds (empty or zero when they do not apply). Unicast only:
/// a broadcast would reach the desks of other zones.
/// </summary>
public sealed class OscOutput : IShowSignalOutput, IDisposable
{
    private readonly ShowOutputConfig _config;
    private readonly UdpClient _udp = new(AddressFamily.InterNetwork);
    private readonly ConcurrentDictionary<string, IPEndPoint?> _endpoints = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Creates the output.</summary>
    /// <param name="config">The receivers in use.</param>
    public OscOutput(ShowOutputConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        _config = config;
        _config.Changed += (_, _) => _endpoints.Clear();   // a host may now point elsewhere
    }

    /// <summary>Gets the address of a signal below a receiver's prefix, such as "/track/start".</summary>
    /// <param name="signal">The signal.</param>
    /// <returns>The address part.</returns>
    public static string AddressOf(ShowSignal signal)
    {
        ArgumentNullException.ThrowIfNull(signal);
        var path = signal.Kind switch
        {
            ShowSignalKind.EntryStarted => "/entry/start",
            ShowSignalKind.BreakStarted => "/break/start",
            ShowSignalKind.WaitStarted => "/wait/start",
            ShowSignalKind.TrackStarted => "/track/start",
            ShowSignalKind.CuePoint => "/cue/" + (signal.CueKind ?? Domain.Teams.CueKind.General).ToString().ToLowerInvariant(),
            ShowSignalKind.FadeStarted => "/fade/start",
            ShowSignalKind.TrackEnded => "/track/end",
            ShowSignalKind.EntryEnded => "/entry/end",
            ShowSignalKind.Stopped => "/stop",
            ShowSignalKind.FavoriteStarted => "/favorite/start",
            ShowSignalKind.HoldStarted => "/hold",
            ShowSignalKind.Test => "/test",
            _ => "/signal",
        };
        return signal.IsRehearsal ? "/rehearsal" + path : path;
    }

    /// <summary>Gets the packets for one receiver: the standard message, and the receiver's own cue address if it applies.</summary>
    /// <param name="target">The receiver.</param>
    /// <param name="signal">The signal.</param>
    /// <returns>The packets.</returns>
    public static IReadOnlyList<byte[]> PacketsFor(OscTarget target, ShowSignal signal)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(signal);
        var packets = new List<byte[]>
        {
            OscEncoder.Encode(
                target.Prefix.TrimEnd('/') + AddressOf(signal),
                signal.ZoneName ?? string.Empty,
                signal.Machine ?? string.Empty,
                signal.Team ?? string.Empty,
                signal.Title ?? string.Empty,
                signal.Label ?? string.Empty,
                signal.Value ?? string.Empty,
                (float)(signal.Duration?.TotalSeconds ?? 0)),
        };

        if (signal is { Kind: ShowSignalKind.CuePoint, Value: { Length: > 0 } value, IsRehearsal: false } && target.CueAddress is { } template)
        {
            var address = template
                .Replace("{value}", value, StringComparison.OrdinalIgnoreCase)
                .Replace("{name}", signal.Label ?? string.Empty, StringComparison.OrdinalIgnoreCase)
                .Replace("{kind}", (signal.CueKind ?? Domain.Teams.CueKind.General).ToString().ToLowerInvariant(), StringComparison.OrdinalIgnoreCase)
                .Replace("{zone}", signal.ZoneName ?? string.Empty, StringComparison.OrdinalIgnoreCase);
            if (address.StartsWith('/'))
            {
                packets.Add(OscEncoder.Encode(address));
            }
        }

        return packets;
    }

    /// <inheritdoc />
    public void Send(ShowSignal signal)
    {
        foreach (var target in _config.Current.Osc.Where(t => t.Takes(signal)))
        {
            if (Resolve(target) is not { } endpoint)
            {
                continue;
            }

            foreach (var packet in PacketsFor(target, signal))
            {
                try
                {
                    _udp.Send(packet, packet.Length, endpoint);
                }
                catch (SocketException)
                {
                    // An unreachable desk must not stop the show; the outputs window shows the target as it is set up.
                }
            }
        }
    }

    /// <summary>Closes the socket.</summary>
    public void Dispose() => _udp.Dispose();

    /// <summary>The receiver's address, looked up once (a name may need DNS); never a broadcast address.</summary>
    private IPEndPoint? Resolve(OscTarget target) =>
        _endpoints.GetOrAdd($"{target.Host}:{target.Port}", _ =>
        {
            try
            {
                var address = IPAddress.TryParse(target.Host, out var parsed)
                    ? parsed
                    : Dns.GetHostAddresses(target.Host).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);
                return address is null || address.Equals(IPAddress.Broadcast) || address.AddressFamily != AddressFamily.InterNetwork
                    ? null
                    : new IPEndPoint(address, target.Port);
            }
            catch (SocketException)
            {
                return null;
            }
        });
}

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
    // A name that cannot be found is tried again after this long: the network may not be up yet.
    private static readonly TimeSpan RetryLookup = TimeSpan.FromSeconds(15);
    private readonly ConcurrentDictionary<string, (IPEndPoint? Endpoint, DateTimeOffset Until)> _endpoints = new(StringComparer.OrdinalIgnoreCase);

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
            ShowSignalKind.Paused => "/pause",
            ShowSignalKind.Resumed => "/resume",
            ShowSignalKind.Seeked => "/seek",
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

        // The value and name come from the event file, perhaps someone else's: in an address they must stay
        // plain words. "*" would start every cue in QLab, and "?", "[", "{" match several.
        if (signal is { Kind: ShowSignalKind.CuePoint, Value: { Length: > 0 } value, IsRehearsal: false } && target.CueAddress is { } template
            && value.Length <= 32 && value.All(IsAddressChar))
        {
            var address = template
                .Replace("{value}", value, StringComparison.OrdinalIgnoreCase)
                .Replace("{name}", AddressPart(signal.Label), StringComparison.OrdinalIgnoreCase)
                .Replace("{kind}", (signal.CueKind ?? Domain.Teams.CueKind.General).ToString().ToLowerInvariant(), StringComparison.OrdinalIgnoreCase)
                .Replace("{zone}", AddressPart(signal.ZoneName), StringComparison.OrdinalIgnoreCase);
            if (address.StartsWith('/'))
            {
                packets.Add(OscEncoder.Encode(address));
            }
        }

        return packets;
    }

    /// <summary>Whether a character may be filled into an address: letters, digits, "." (cue 12.5), "-" and "_".</summary>
    private static bool IsAddressChar(char c) => char.IsAsciiLetterOrDigit(c) || c is '.' or '-' or '_';

    /// <summary>A name made fit for an address: every other character becomes "_".</summary>
    private static string AddressPart(string? text) =>
        string.Concat((text ?? string.Empty).Take(60).Select(c => IsAddressChar(c) ? c : '_'));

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

    /// <summary>
    /// The receiver's address, looked up once (a name may need DNS); never a
    /// broadcast or multicast address. A failed lookup is kept only a short
    /// while, so a laptop started before the network still finds the desk.
    /// </summary>
    private IPEndPoint? Resolve(OscTarget target)
    {
        var key = $"{target.Host}:{target.Port}";
        var now = DateTimeOffset.UtcNow;
        if (_endpoints.TryGetValue(key, out var known) && (known.Endpoint is not null || now < known.Until))
        {
            return known.Endpoint;
        }

        var endpoint = Lookup(target);
        _endpoints[key] = (endpoint, now + RetryLookup);
        return endpoint;
    }

    private static IPEndPoint? Lookup(OscTarget target)
    {
        try
        {
            var address = IPAddress.TryParse(target.Host, out var parsed)
                ? parsed
                : Dns.GetHostAddresses(target.Host).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);
            var first = address?.GetAddressBytes()[0];
            return address is null || address.AddressFamily != AddressFamily.InterNetwork
                   || address.Equals(IPAddress.Broadcast) || first is >= 224 and <= 239
                ? null
                : new IPEndPoint(address, target.Port);
        }
        catch (Exception e) when (e is SocketException or ArgumentException)
        {
            return null;
        }
    }
}

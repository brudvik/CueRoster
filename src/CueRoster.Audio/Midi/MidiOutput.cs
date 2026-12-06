using CueRoster.Application.Outputs;
using CueRoster.Application.Playback;

namespace CueRoster.Audio.Midi;

/// <summary>
/// Sends show signals to the MIDI receivers set up on this computer. Ports
/// are opened on first use and kept open; a port that is gone (unplugged) is
/// tried again on the next signal.
/// </summary>
public sealed class MidiOutput : IShowSignalOutput, IDisposable
{
    private readonly ShowOutputConfig _config;
    private readonly Dictionary<string, IMidiPort> _open = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();

    /// <summary>Creates the output.</summary>
    /// <param name="config">The receivers in use.</param>
    public MidiOutput(ShowOutputConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        _config = config;
        _config.Changed += (_, _) => CloseAll();
    }

    /// <inheritdoc />
    public void Send(ShowSignal signal)
    {
        foreach (var target in _config.Current.Midi.Where(t => t.Takes(signal)))
        {
            var messages = MidiMessages.For(target, signal);
            if (messages.Count == 0)
            {
                continue;
            }

            lock (_gate)
            {
                if (!_open.TryGetValue(target.Port, out var port))
                {
                    port = MidiPortList.Open(target.Port);
                    if (port is null)
                    {
                        continue;
                    }

                    _open[target.Port] = port;
                }

                try
                {
                    foreach (var message in messages)
                    {
                        port.Send(message);
                    }
                }
                catch (IOException)
                {
                    // Unplugged: close it, and open it again next time.
                    port.Dispose();
                    _open.Remove(target.Port);
                }
            }
        }
    }

    /// <summary>Closes the ports.</summary>
    public void Dispose() => CloseAll();

    private void CloseAll()
    {
        lock (_gate)
        {
            foreach (var port in _open.Values)
            {
                port.Dispose();
            }

            _open.Clear();
        }
    }
}

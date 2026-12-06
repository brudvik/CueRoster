using CueRoster.Application.Outputs;

namespace CueRoster.Audio.Midi;

/// <summary>An open MIDI port.</summary>
internal interface IMidiPort : IDisposable
{
    /// <summary>Sends one complete message (a short message or a system exclusive).</summary>
    /// <param name="message">The bytes.</param>
    void Send(byte[] message);
}

/// <summary>
/// This computer's MIDI ports: Windows through winmm, Linux through ALSA's raw
/// MIDI devices, macOS through CoreMIDI.
/// </summary>
public sealed class MidiPortList : IMidiPortList
{
    /// <inheritdoc />
    public IReadOnlyList<string> Names() =>
        OperatingSystem.IsWindows() ? WindowsMidi.Names()
        : OperatingSystem.IsLinux() ? LinuxMidi.Names()
        : OperatingSystem.IsMacOS() ? MacMidi.Names()
        : [];

    /// <summary>Opens a port by name; <see langword="null"/> when it is not there (unplugged).</summary>
    /// <param name="name">The port's name.</param>
    /// <returns>The port, or <see langword="null"/>.</returns>
    internal static IMidiPort? Open(string name) =>
        OperatingSystem.IsWindows() ? WindowsMidi.Open(name)
        : OperatingSystem.IsLinux() ? LinuxMidi.Open(name)
        : OperatingSystem.IsMacOS() ? MacMidi.Open(name)
        : null;
}

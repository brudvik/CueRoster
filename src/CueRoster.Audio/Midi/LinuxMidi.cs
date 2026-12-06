namespace CueRoster.Audio.Midi;

/// <summary>
/// MIDI on Linux through ALSA's raw MIDI devices (/dev/snd/midiC{card}D{device}):
/// a message is written to the device file as it is. Named after the card,
/// such as "UM-ONE (midiC1D0)".
/// </summary>
internal sealed class LinuxMidi : IMidiPort
{
    private const string Folder = "/dev/snd";
    private readonly FileStream _stream;

    private LinuxMidi(FileStream stream) => _stream = stream;

    /// <summary>Gets the names of the raw MIDI devices.</summary>
    /// <returns>The names.</returns>
    public static IReadOnlyList<string> Names() =>
        Directory.Exists(Folder)
            ? [.. Directory.GetFiles(Folder, "midiC*D*").Select(Path.GetFileName).OfType<string>().Order(StringComparer.Ordinal).Select(Label)]
            : [];

    /// <summary>Opens a device by its name.</summary>
    /// <param name="name">A name from <see cref="Names"/>.</param>
    /// <returns>The port, or <see langword="null"/> when it is gone or not allowed.</returns>
    public static IMidiPort? Open(string name)
    {
        var file = Directory.Exists(Folder)
            ? Directory.GetFiles(Folder, "midiC*D*").FirstOrDefault(f => Label(Path.GetFileName(f)) == name)
            : null;
        try
        {
            return file is null ? null : new LinuxMidi(new FileStream(file, FileMode.Open, FileAccess.Write, FileShare.ReadWrite));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;   // the user may need to be in the "audio" group
        }
    }

    /// <inheritdoc />
    public void Send(byte[] message)
    {
        _stream.Write(message);
        _stream.Flush();
    }

    /// <inheritdoc />
    public void Dispose() => _stream.Dispose();

    /// <summary>"midiC1D0" with its card's name in front, read from /proc/asound.</summary>
    private static string Label(string file)
    {
        var card = file["midiC".Length..file.IndexOf('D', StringComparison.Ordinal)];
        try
        {
            var id = File.ReadAllText($"/proc/asound/card{card}/id").Trim();
            return $"{id} ({file})";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return file;
        }
    }
}

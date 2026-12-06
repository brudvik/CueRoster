namespace CueRoster.Audio.Tests;

/// <summary>
/// Writes small, real audio files for tests. Only AAC cannot be written here
/// (it needs an encoder), so <c>Fixtures/tone.m4a</c> is the one binary fixture.
/// </summary>
internal static class TestSound
{
    /// <summary>
    /// Writes a 16-bit mono PCM WAV file containing a 440 Hz tone.
    /// </summary>
    /// <param name="path">Where to write the file.</param>
    /// <param name="duration">How long the tone lasts.</param>
    /// <param name="sampleRate">Samples per second.</param>
    /// <param name="silenceBefore">Silence before the tone.</param>
    /// <param name="silenceAfter">Silence after the tone.</param>
    public static void WriteWav(string path, TimeSpan duration, int sampleRate = 44100,
        TimeSpan silenceBefore = default, TimeSpan silenceAfter = default)
    {
        var before = (int)(silenceBefore.TotalSeconds * sampleRate);
        var tone = (int)(duration.TotalSeconds * sampleRate);
        var samples = before + tone + (int)(silenceAfter.TotalSeconds * sampleRate);
        const short channels = 1;
        const short bitsPerSample = 16;
        var dataBytes = samples * channels * bitsPerSample / 8;

        using var writer = new BinaryWriter(File.Create(path));
        writer.Write("RIFF"u8);
        writer.Write(36 + dataBytes);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);                                   // size of the fmt chunk
        writer.Write((short)1);                             // PCM
        writer.Write(channels);
        writer.Write(sampleRate);
        writer.Write(sampleRate * channels * bitsPerSample / 8); // byte rate
        writer.Write((short)(channels * bitsPerSample / 8));    // block align
        writer.Write(bitsPerSample);
        writer.Write("data"u8);
        writer.Write(dataBytes);

        for (var i = 0; i < samples; i++)
        {
            var playing = i >= before && i < before + tone;
            writer.Write(playing ? (short)(Math.Sin(2 * Math.PI * 440 * i / sampleRate) * short.MaxValue * 0.25) : (short)0);
        }
    }
}

/// <summary>A temporary folder deleted when the test ends.</summary>
internal sealed class TempFolder : IDisposable
{
    public TempFolder() => Directory.CreateDirectory(Path);

    public string Path { get; } =
        System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cueroster-tests", Guid.NewGuid().ToString("N"));

    public string Combine(string name) => System.IO.Path.Combine(Path, name);

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
            // A scanner may still hold a file; the OS cleans temp eventually.
        }
    }
}

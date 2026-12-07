namespace CueRoster.Application.Music;

/// <summary>
/// Makes short pieces of music for the demo event: a chord progression
/// played as soft arpeggios over a bass line, as 16-bit mono WAV. Made on
/// the spot, so the demo needs no music files and carries no one's copyright.
/// </summary>
public static class DemoMusic
{
    /// <summary>The sample rate: low, to keep the demo small, and plenty for a sine-based tune.</summary>
    public const int SampleRate = 16000;

    // Semitones above the key for the I–V–vi–IV progression, the most familiar one in pop music.
    private static readonly int[][] Chords = [[0, 4, 7], [7, 11, 14], [9, 12, 16], [5, 9, 12]];

    /// <summary>Builds a piece.</summary>
    /// <param name="seed">Chooses the key and tempo, so each team's music sounds different.</param>
    /// <param name="length">How long the piece is; at least two seconds.</param>
    /// <returns>The WAV file's bytes.</returns>
    public static byte[] Create(int seed, TimeSpan length)
    {
        var total = (int)(Math.Max(2, length.TotalSeconds) * SampleRate);
        var key = 48 + (Math.Abs(seed) * 5 % 12);             // a key between C3 and B3
        var bpm = 96 + (Math.Abs(seed) * 7 % 36);             // 96–131 beats per minute
        var eighth = SampleRate * 60 / bpm / 2;
        var samples = new double[total];

        for (var start = 0; start < total; start += eighth)
        {
            var step = start / eighth;
            var chord = Chords[step / 8 % Chords.Length];

            // Up and down the chord, an octave higher, eight notes to a bar.
            int[] pattern = [0, 1, 2, 1, 0, 1, 2, 1];
            Note(samples, start, eighth * 2, Frequency(key + 12 + chord[pattern[step % 8]]), 0.22);
            if (step % 4 == 0)
            {
                Note(samples, start, eighth * 4, Frequency(key - 12 + chord[0]), 0.30);
            }
        }

        // Fade the last two seconds, as an edited competition track would end.
        var fade = Math.Min(total, SampleRate * 2);
        for (var i = 0; i < fade; i++)
        {
            samples[total - fade + i] *= 1.0 - ((double)i / fade);
        }

        return Wav(samples);
    }

    private static double Frequency(int midiNote) => 440.0 * Math.Pow(2, (midiNote - 69) / 12.0);

    // A sine with a little second harmonic, a quick attack and an exponential decay: a soft electric piano.
    private static void Note(double[] samples, int start, int length, double frequency, double volume)
    {
        var end = Math.Min(samples.Length, start + length);
        for (var i = start; i < end; i++)
        {
            var t = (double)(i - start) / SampleRate;
            var envelope = Math.Min(1.0, (i - start) / 80.0) * Math.Exp(-3.5 * t);
            var wave = Math.Sin(2 * Math.PI * frequency * t) + (0.25 * Math.Sin(4 * Math.PI * frequency * t));
            samples[i] += wave * envelope * volume;
        }
    }

    private static byte[] Wav(double[] samples)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        var dataBytes = samples.Length * 2;
        writer.Write("RIFF"u8);
        writer.Write(36 + dataBytes);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);              // PCM
        writer.Write((short)1);              // mono
        writer.Write(SampleRate);
        writer.Write(SampleRate * 2);        // bytes per second
        writer.Write((short)2);              // bytes per frame
        writer.Write((short)16);             // bits per sample
        writer.Write("data"u8);
        writer.Write(dataBytes);
        foreach (var sample in samples)
        {
            writer.Write((short)(Math.Clamp(sample, -1.0, 1.0) * short.MaxValue * 0.8));
        }

        writer.Flush();
        return stream.ToArray();
    }
}

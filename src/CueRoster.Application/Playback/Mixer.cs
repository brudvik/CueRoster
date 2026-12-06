namespace CueRoster.Application.Playback;

// The master bus of the show output: equaliser, master volume and levels.

/// <summary>
/// The equaliser on the show output, in dB per band (0 is flat): a low shelf
/// at 100 Hz, a broad mid band at 1 kHz and a high shelf at 8 kHz. Like the
/// equaliser on a small mixing desk, it is for adapting the music to the
/// hall's speakers (a boomy gym, a dull speaker), not for remixing it.
/// </summary>
/// <param name="Low">Bass, from -<see cref="Limit"/> to +<see cref="Limit"/> dB.</param>
/// <param name="Mid">Middle, from -<see cref="Limit"/> to +<see cref="Limit"/> dB.</param>
/// <param name="High">Treble, from -<see cref="Limit"/> to +<see cref="Limit"/> dB.</param>
public sealed record Equalizer(double Low, double Mid, double High)
{
    /// <summary>The largest boost or cut of a band, in dB.</summary>
    public const double Limit = 12;

    /// <summary>Gets the equaliser that leaves the sound unchanged.</summary>
    public static Equalizer Flat { get; } = new(0, 0, 0);

    /// <summary>Gets whether every band is at 0 dB.</summary>
    public bool IsFlat => Low == 0 && Mid == 0 && High == 0;

    /// <summary>Returns the equaliser with every band inside ±<see cref="Limit"/> dB, rounded to 0.5 dB.</summary>
    /// <returns>The safe equaliser; a band that is not a number becomes 0.</returns>
    public Equalizer Clamped() => new(Band(Low), Band(Mid), Band(High));

    private static double Band(double db) =>
        double.IsFinite(db) ? Math.Round(Math.Clamp(db, -Limit, Limit) * 2, MidpointRounding.AwayFromZero) / 2 : 0;
}

/// <summary>
/// The level of the show output since it was last read, per side: the
/// loudest sample (peak) and the average power (RMS), both 1.0 at full scale.
/// </summary>
/// <param name="PeakLeft">The left peak.</param>
/// <param name="PeakRight">The right peak.</param>
/// <param name="RmsLeft">The left RMS.</param>
/// <param name="RmsRight">The right RMS.</param>
public sealed record AudioLevels(float PeakLeft, float PeakRight, float RmsLeft, float RmsRight)
{
    /// <summary>Gets the levels of silence, or of an output that is not open.</summary>
    public static AudioLevels Silent { get; } = new(0, 0, 0, 0);
}

/// <summary>Draws an overview of a music file for the screen.</summary>
public interface IWaveformReader
{
    /// <summary>Reads the loudest sample of each of <paramref name="buckets"/> equal slices of the file.</summary>
    /// <remarks>Slow (it decodes the whole file): call it off the UI thread.</remarks>
    /// <param name="path">The file.</param>
    /// <param name="buckets">How many slices, 1 to 100 000.</param>
    /// <returns>The peaks (1.0 = full scale), or <see langword="null"/> when the file cannot be read.</returns>
    float[]? Read(string path, int buckets);
}

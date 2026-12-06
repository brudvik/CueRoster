namespace CueRoster.Domain.Music;

/// <summary>
/// How loud a music file is, measured once when it is imported, so every
/// team's music can play at the same loudness without touching the mixer.
/// </summary>
/// <param name="Integrated">Integrated loudness per EBU R128, in LUFS (such as -9.5).</param>
/// <param name="Peak">The highest sample, where 1.0 is full scale.</param>
public sealed record Loudness(double Integrated, double Peak)
{
    /// <summary>The loudness every track is brought to, in LUFS: the common level for streamed music.</summary>
    public const double Target = -14.0;

    /// <summary>The highest a sample may reach after raising a quiet track: -1 dBFS, a little headroom.</summary>
    public const double PeakCeiling = 0.891;

    /// <summary>The most a track is lowered, in dB, so a mismeasured file is never made inaudible.</summary>
    public const double MaxCutDb = -20.0;

    /// <summary>The most a quiet track is raised, in dB.</summary>
    public const double MaxBoostDb = 10.0;

    /// <summary>Gets how long the file is silent before the music starts, if measured.</summary>
    public TimeSpan? LeadingSilence { get; init; }

    /// <summary>Gets how long the file is silent after the music ends, if measured.</summary>
    public TimeSpan? TrailingSilence { get; init; }

    /// <summary>Gets a valid measurement, or throws.</summary>
    /// <param name="integrated">Loudness in LUFS.</param>
    /// <param name="peak">Sample peak.</param>
    /// <returns>The measurement.</returns>
    /// <exception cref="DomainException">A value is not a finite number in range.</exception>
    public static Loudness Create(double integrated, double peak)
    {
        if (!double.IsFinite(integrated) || integrated is < -70 or > 10 || !double.IsFinite(peak) || peak is <= 0 or > 16)
        {
            throw new DomainException(DomainErrorCode.InvalidAudioAsset, "Loudness measurement out of range.");
        }

        return new Loudness(integrated, peak);
    }

    /// <summary>
    /// Gets the volume factor that brings the track to <see cref="Target"/>.
    /// A quiet track is raised only as far as its peak allows, because
    /// raising it further would clip; there is no limiter in the chain.
    /// </summary>
    /// <returns>The linear volume factor (1.0 = unchanged).</returns>
    public double Gain()
    {
        var db = Target - Integrated;
        var headroomDb = 20 * Math.Log10(PeakCeiling / Peak);
        if (db > 0)
        {
            db = Math.Min(db, Math.Max(0, headroomDb));
        }

        return Math.Pow(10, Math.Clamp(db, MaxCutDb, MaxBoostDb) / 20);
    }
}

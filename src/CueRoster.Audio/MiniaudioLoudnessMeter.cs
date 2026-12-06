using CueRoster.Application.Playback;
using CueRoster.Audio.Native;
using CueRoster.Domain;
using CueRoster.Domain.Music;

namespace CueRoster.Audio;

/// <summary>
/// <see cref="ILoudnessMeter"/> in the native library (see
/// <c>native/cueroster_loudness.c</c>): BS.1770 integrated loudness and the
/// sample peak, decoded with miniaudio or the operating system.
/// </summary>
public sealed class MiniaudioLoudnessMeter : ILoudnessMeter
{
    /// <summary>Creates the meter and makes sure the native library can be found.</summary>
    public MiniaudioLoudnessMeter() => NativeLibraryResolver.EnsureRegistered();

    /// <inheritdoc />
    public Loudness? Measure(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        try
        {
            return FfmpegFallback.Read(path, file =>
            {
                NativeMethods.Check(
                    NativeMethods.MeasureLoudness(file, out var lufs, out var peak, out var lead, out var tail), "Measuring loudness");
                return Loudness.Create(lufs, peak) with
                {
                    LeadingSilence = TimeSpan.FromMilliseconds(lead),
                    TrailingSilence = TimeSpan.FromMilliseconds(tail),
                };
            });
        }
        catch (Exception ex) when (ex is AudioException or DomainException)
        {
            // Silence or an unreadable file: it plays unchanged, which is what
            // happened before loudness was measured at all.
            return null;
        }
    }
}

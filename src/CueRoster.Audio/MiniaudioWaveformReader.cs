using CueRoster.Application.Playback;
using CueRoster.Audio.Native;

namespace CueRoster.Audio;

/// <summary>
/// <see cref="IWaveformReader"/> in the native library (see
/// <c>native/cueroster_waveform.c</c>), decoded with miniaudio or the
/// operating system, or FFmpeg when neither can.
/// </summary>
public sealed class MiniaudioWaveformReader : IWaveformReader
{
    /// <summary>Creates the reader and makes sure the native library can be found.</summary>
    public MiniaudioWaveformReader() => NativeLibraryResolver.EnsureRegistered();

    /// <inheritdoc />
    public float[]? Read(string path, int buckets)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentOutOfRangeException.ThrowIfLessThan(buckets, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(buckets, 100_000);
        try
        {
            return FfmpegFallback.Read(path, file =>
            {
                var peaks = new float[buckets];
                unsafe
                {
                    fixed (float* p = peaks)
                    {
                        NativeMethods.Check(NativeMethods.Waveform(file, buckets, p), "Reading the waveform");
                    }
                }

                return peaks;
            });
        }
        catch (AudioException)
        {
            // Only a picture: the music still plays without it.
            return null;
        }
    }
}

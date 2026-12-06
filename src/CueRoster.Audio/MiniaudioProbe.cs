using System.Text;
using CueRoster.Application.Playback;
using CueRoster.Audio.Native;

namespace CueRoster.Audio;

/// <summary>
/// <see cref="IAudioProbe"/> using miniaudio's decoders: reads a file's length
/// without opening a sound device, so it also works on computers without
/// sound hardware and on build servers.
/// </summary>
public sealed class MiniaudioProbe : IAudioProbe
{
    /// <summary>Creates the probe and makes sure the native library can be found.</summary>
    public MiniaudioProbe() => NativeLibraryResolver.EnsureRegistered();

    /// <inheritdoc />
    public TimeSpan GetDuration(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        return FfmpegFallback.Read(path, file =>
        {
            NativeMethods.Check(NativeMethods.ProbeLength(file, out var lengthMs), $"Reading '{Path.GetFileName(path)}'");
            return TimeSpan.FromMilliseconds(lengthMs);
        });
    }
}

/// <summary><see cref="IAudioDevices"/> listing miniaudio's playback devices.</summary>
public sealed class MiniaudioDevices : IAudioDevices
{
    // miniaudio device names are at most 255 bytes plus the terminator.
    private const int NameBufferSize = 256;

    /// <summary>Creates the device list and makes sure the native library can be found.</summary>
    public MiniaudioDevices() => NativeLibraryResolver.EnsureRegistered();

    /// <inheritdoc />
    public unsafe IReadOnlyList<string> GetPlaybackDevices()
    {
        var count = NativeMethods.DeviceCount();
        if (count <= 0)
        {
            return [];
        }

        var names = new List<string>(count);
        var buffer = stackalloc byte[NameBufferSize];
        for (var i = 0; i < count; i++)
        {
            if (NativeMethods.DeviceName(i, buffer, NameBufferSize) == 0)
            {
                names.Add(Encoding.UTF8.GetString(new ReadOnlySpan<byte>(buffer, NameBufferSize)).TrimEnd('\0'));
            }
        }

        return names;
    }
}

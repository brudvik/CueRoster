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
    public IReadOnlyList<string> GetPlaybackDevices() => [.. Enumerate().Select(device => device.Name)];

    /// <inheritdoc />
    public int? GetDefaultPlaybackDevice()
    {
        var index = Enumerate().FindIndex(device => device.IsDefault);
        return index >= 0 ? index : null;
    }

    private static unsafe List<(string Name, bool IsDefault)> Enumerate()
    {
        var count = NativeMethods.DeviceCount();
        var devices = new List<(string Name, bool IsDefault)>(Math.Max(0, count));
        var buffer = stackalloc byte[NameBufferSize];
        for (var i = 0; i < count; i++)
        {
            // 0: a device; 1: the system's default device. A device whose name
            // cannot be read keeps its place, so positions match the engine's.
            var result = NativeMethods.DeviceName(i, buffer, NameBufferSize);
            var name = result is 0 or 1 ? NameIn(new ReadOnlySpan<byte>(buffer, NameBufferSize)) : $"#{i + 1}";
            devices.Add((name, result == 1));
        }

        return devices;
    }

    /// <summary>
    /// The name in the buffer, up to its terminator. The buffer is reused for
    /// every device, so after a shorter name the rest of a longer one is still
    /// there: it must not become part of the name.
    /// </summary>
    /// <param name="buffer">The bytes written by the native library.</param>
    /// <returns>The name.</returns>
    internal static string NameIn(ReadOnlySpan<byte> buffer)
    {
        var end = buffer.IndexOf((byte)0);
        return Encoding.UTF8.GetString(end < 0 ? buffer : buffer[..end]);
    }
}

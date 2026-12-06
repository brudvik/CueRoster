using System.Diagnostics;
using System.ComponentModel;

namespace CueRoster.Audio.Tests;

/// <summary>
/// AAC in .m4a: decoded by Media Foundation on Windows, Audio Toolbox on
/// macOS, and through ffmpeg on Linux when it is installed.
/// </summary>
public sealed class AacTests : IDisposable
{
    private static readonly TimeSpan Tolerance = TimeSpan.FromMilliseconds(80);
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private static string Fixture => Path.Combine(AppContext.BaseDirectory, "Fixtures", "tone.m4a");

    // On Linux AAC needs ffmpeg; without it there is nothing to test.
    private static bool CanDecode => !OperatingSystem.IsLinux() || HasFfmpeg();

    [Fact]
    public void Probe_reads_the_length_of_an_m4a_file()
    {
        if (!CanDecode)
        {
            return;
        }

        var path = _temp.Combine($"{new string('a', 64)}.m4a");
        File.Copy(Fixture, path);

        var length = new MiniaudioProbe().GetDuration(path);

        Assert.InRange(length, TimeSpan.FromSeconds(1) - Tolerance, TimeSpan.FromSeconds(1) + Tolerance);
    }

    [Fact]
    public void An_m4a_clip_loads_with_its_length_and_can_seek()
    {
        if (!CanDecode)
        {
            return;
        }

        var path = _temp.Combine($"{new string('b', 64)}.m4a");
        File.Copy(Fixture, path);
        using var output = new MiniaudioOutputFactory().Open(deviceIndex: null);
        using var clip = output.Load(path);

        Assert.InRange(clip.Length, TimeSpan.FromSeconds(1) - Tolerance, TimeSpan.FromSeconds(1) + Tolerance);
        clip.Seek(TimeSpan.FromMilliseconds(500));
        Assert.InRange(clip.Position, TimeSpan.FromMilliseconds(490), TimeSpan.FromMilliseconds(510));
    }

    private static bool HasFfmpeg()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("ffmpeg", "-version")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
            });
            process?.WaitForExit();
            return process?.ExitCode == 0;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }
}

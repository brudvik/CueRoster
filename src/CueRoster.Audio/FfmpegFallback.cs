using System.ComponentModel;
using System.Diagnostics;
using CueRoster.Application.Playback;

namespace CueRoster.Audio;

/// <summary>
/// On Linux, where the operating system has no AAC decoder, converts a file
/// miniaudio cannot read (such as .m4a) to FLAC with <c>ffmpeg</c>, if it is
/// installed, and keeps the result in a cache.
/// </summary>
/// <remarks>
/// Windows and macOS decode AAC in the native library (see
/// <c>native/cueroster_osdecode.c</c>), so this only runs on Linux. The
/// original file is kept in the event and the media store; the FLAC copy is a
/// local cache, named by the original's content hash, so it is made once per
/// computer. ffmpeg is started with an argument list, never through a shell,
/// so file names cannot be read as commands.
/// </remarks>
internal static class FfmpegFallback
{
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    /// <summary>Gets the cache folder: LocalApplicationData/CueRoster/converted.</summary>
    public static string CacheRoot { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CueRoster", "converted");

    /// <summary>
    /// Runs <paramref name="read"/> on the file; if that fails on Linux, runs
    /// it again on a FLAC copy made by ffmpeg. Elsewhere the error stands.
    /// </summary>
    /// <typeparam name="T">The result type.</typeparam>
    /// <param name="path">The audio file.</param>
    /// <param name="read">Reads or loads a file.</param>
    /// <returns>What <paramref name="read"/> returned.</returns>
    /// <exception cref="AudioException">The file cannot be read, and no conversion helped.</exception>
    public static T Read<T>(string path, Func<string, T> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        try
        {
            return read(path);
        }
        catch (AudioException) when (OperatingSystem.IsLinux() && TryConvert(path) is { } converted)
        {
            return read(converted);
        }
    }

    /// <summary>
    /// Finds ffmpeg in the PATH folders that are absolute paths. A bare name
    /// could also be found in the current folder, where a planted file could
    /// be run instead of the real ffmpeg.
    /// </summary>
    /// <returns>The full path, or <see langword="null"/> if it is not installed.</returns>
    private static string? FindFfmpeg()
    {
        var name = OperatingSystem.IsWindows() ? "ffmpeg.exe" : "ffmpeg";
        return (Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
            .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Where(Path.IsPathFullyQualified)
            .Select(folder => Path.Combine(folder, name))
            .FirstOrDefault(File.Exists);
    }

    /// <summary>Converts to a cached FLAC file; <see langword="null"/> if ffmpeg is missing or fails.</summary>
    /// <param name="path">The original file.</param>
    /// <returns>The FLAC file, or <see langword="null"/>.</returns>
    private static string? TryConvert(string path)
    {
        var target = Path.Combine(CacheRoot, Path.GetFileNameWithoutExtension(path) + ".flac");
        if (File.Exists(target))
        {
            return target;
        }

        if (FindFfmpeg() is not { } ffmpeg)
        {
            return null;
        }

        Directory.CreateDirectory(CacheRoot);
        var temp = target + ".part";

        // The file may come from someone else's document. Only local files and
        // a few audio containers are allowed, so a file that is really, say, a
        // playlist of web addresses cannot make ffmpeg fetch anything.
        var start = new ProcessStartInfo(ffmpeg)
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            ArgumentList =
            {
                "-nostdin", "-v", "error", "-y",
                "-protocol_whitelist", "file", "-format_whitelist", "mov,aac,mp3,ogg,flac,wav,matroska",
                "-i", Path.GetFullPath(path), "-vn", "-c:a", "flac", "-f", "flac", temp,
            },
        };

        try
        {
            using var process = Process.Start(start);
            if (process is null)
            {
                return null;
            }

            // Read the pipes so a chatty ffmpeg cannot block on a full buffer.
            _ = process.StandardOutput.ReadToEndAsync();
            _ = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(Timeout))
            {
                process.Kill(entireProcessTree: true);
                return null;
            }

            if (process.ExitCode != 0 || !File.Exists(temp))
            {
                return null;
            }

            File.Move(temp, target, overwrite: true);
            return target;
        }
        catch (Win32Exception)
        {
            // ffmpeg is not installed.
            return null;
        }
        finally
        {
            if (File.Exists(temp))
            {
                File.Delete(temp);
            }
        }
    }
}

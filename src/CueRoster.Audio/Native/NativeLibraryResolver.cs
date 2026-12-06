using System.Reflection;
using System.Runtime.InteropServices;

namespace CueRoster.Audio.Native;

/// <summary>
/// Finds the native audio library for the platform the app runs on.
/// </summary>
/// <remarks>
/// The build copies every platform's library to
/// <c>runtimes/&lt;rid&gt;/native/</c> next to the application. .NET only
/// probes that layout for NuGet packages, so this resolver points it at the
/// right file: <c>win-x64</c>, <c>win-arm64</c>, <c>linux-x64</c>,
/// <c>linux-arm64</c> or <c>osx</c> (one universal file for both Mac CPUs).
/// </remarks>
internal static class NativeLibraryResolver
{
    private static int _registered;

    /// <summary>Registers the resolver once; later calls do nothing.</summary>
    public static void EnsureRegistered()
    {
        if (Interlocked.Exchange(ref _registered, 1) == 0)
        {
            NativeLibrary.SetDllImportResolver(typeof(NativeLibraryResolver).Assembly, Resolve);
        }
    }

    private static IntPtr Resolve(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (libraryName != NativeMethods.Library)
        {
            return IntPtr.Zero;
        }

        var path = Path.Combine(AppContext.BaseDirectory, "runtimes", RuntimeFolder(), "native", FileName());
        if (NativeLibrary.TryLoad(path, out var handle))
        {
            return handle;
        }

        // Not found next to the app (for example a packaged build that flattens
        // native files): look in the application's own folder only. The
        // default search can include the current folder, where a planted
        // library next to a double-clicked document could be loaded.
        return NativeLibrary.TryLoad(libraryName, assembly, DllImportSearchPath.AssemblyDirectory, out handle)
            ? handle
            : IntPtr.Zero;
    }

    private static string RuntimeFolder()
    {
        var arch = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "arm64" : "x64";
        if (OperatingSystem.IsWindows())
        {
            return $"win-{arch}";
        }

        return OperatingSystem.IsMacOS() ? "osx" : $"linux-{arch}";
    }

    private static string FileName()
    {
        if (OperatingSystem.IsWindows())
        {
            return "cueroster_audio.dll";
        }

        return OperatingSystem.IsMacOS() ? "libcueroster_audio.dylib" : "libcueroster_audio.so";
    }
}

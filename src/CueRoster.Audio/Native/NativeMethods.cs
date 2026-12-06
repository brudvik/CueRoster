using System.Runtime.InteropServices;

namespace CueRoster.Audio.Native;

/// <summary>
/// The functions exported by the native <c>cueroster_audio</c> library
/// (<c>native/cueroster_audio.c</c>). See that file for what each one does.
/// </summary>
/// <remarks>
/// Handles are opaque pointers owned by <see cref="EngineHandle"/> and
/// <see cref="SoundHandle"/>; strings are UTF-8; times are milliseconds.
/// Functions return 0 on success or a negative miniaudio result code.
/// </remarks>
internal static partial class NativeMethods
{
    /// <summary>The library name without platform prefix or extension.</summary>
    public const string Library = "cueroster_audio";

    [LibraryImport(Library, EntryPoint = "cra_device_count")]
    public static partial int DeviceCount();

    [LibraryImport(Library, EntryPoint = "cra_device_name")]
    public static unsafe partial int DeviceName(int index, byte* buffer, int bufferSize);

    [LibraryImport(Library, EntryPoint = "cra_engine_create")]
    public static partial int EngineCreate(int deviceIndex, out IntPtr engine);

    [LibraryImport(Library, EntryPoint = "cra_engine_destroy")]
    public static partial void EngineDestroy(IntPtr engine);

    [LibraryImport(Library, EntryPoint = "cra_engine_is_running")]
    public static partial int EngineIsRunning(EngineHandle engine);

    [LibraryImport(Library, EntryPoint = "cra_engine_set_eq")]
    public static partial int EngineSetEq(EngineHandle engine, float lowDb, float midDb, float highDb);

    [LibraryImport(Library, EntryPoint = "cra_engine_set_master_volume")]
    public static partial int EngineSetMasterVolume(EngineHandle engine, float volume);

    [LibraryImport(Library, EntryPoint = "cra_engine_levels")]
    public static unsafe partial int EngineLevels(EngineHandle engine, float* peak, float* rms);

    [LibraryImport(Library, EntryPoint = "cra_waveform", StringMarshalling = StringMarshalling.Utf8)]
    public static unsafe partial int Waveform(string path, int buckets, float* peaks);

    [LibraryImport(Library, EntryPoint = "cra_sound_load", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int SoundLoad(EngineHandle engine, string path, out IntPtr sound);

    [LibraryImport(Library, EntryPoint = "cra_sound_destroy")]
    public static partial void SoundDestroy(IntPtr sound);

    [LibraryImport(Library, EntryPoint = "cra_sound_start")]
    public static partial int SoundStart(SoundHandle sound);

    [LibraryImport(Library, EntryPoint = "cra_sound_stop")]
    public static partial int SoundStop(SoundHandle sound);

    [LibraryImport(Library, EntryPoint = "cra_sound_is_playing")]
    public static partial int SoundIsPlaying(SoundHandle sound);

    [LibraryImport(Library, EntryPoint = "cra_sound_at_end")]
    public static partial int SoundAtEnd(SoundHandle sound);

    [LibraryImport(Library, EntryPoint = "cra_sound_seek")]
    public static partial int SoundSeek(SoundHandle sound, ulong positionMs);

    [LibraryImport(Library, EntryPoint = "cra_sound_position")]
    public static partial int SoundPosition(SoundHandle sound, out ulong positionMs);

    [LibraryImport(Library, EntryPoint = "cra_sound_length")]
    public static partial int SoundLength(SoundHandle sound, out ulong lengthMs);

    [LibraryImport(Library, EntryPoint = "cra_sound_set_volume")]
    public static partial int SoundSetVolume(SoundHandle sound, float volume);

    [LibraryImport(Library, EntryPoint = "cra_sound_fade")]
    public static partial int SoundFade(SoundHandle sound, float from, float volume, ulong durationMs);

    [LibraryImport(Library, EntryPoint = "cra_probe_length", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int ProbeLength(string path, out ulong lengthMs);

    [LibraryImport(Library, EntryPoint = "cra_measure_loudness", StringMarshalling = StringMarshalling.Utf8)]
    public static partial int MeasureLoudness(string path, out double lufs, out double peak, out ulong leadMs, out ulong tailMs);

    [LibraryImport(Library, EntryPoint = "cra_ltc_create")]
    public static partial int LtcCreate(EngineHandle engine, int fps, float level, out IntPtr ltc);

    [LibraryImport(Library, EntryPoint = "cra_ltc_set")]
    public static partial int LtcSet(IntPtr ltc, int running, ulong frame);

    [LibraryImport(Library, EntryPoint = "cra_ltc_destroy")]
    public static partial void LtcDestroy(IntPtr ltc);

    [LibraryImport(Library, EntryPoint = "cra_ltc_frame_bits")]
    public static unsafe partial int LtcFrameBits(int fps, int hours, int minutes, int seconds, int frames, byte* bits);

    /// <summary>Throws an <see cref="Application.Playback.AudioException"/> when a native call failed.</summary>
    /// <param name="result">The value the native function returned.</param>
    /// <param name="what">What was attempted, for the message.</param>
    public static void Check(int result, string what)
    {
        if (result < 0)
        {
            throw new Application.Playback.AudioException($"{what} failed (miniaudio result {result}).");
        }
    }
}

/// <summary>Owns a native engine and destroys it exactly once.</summary>
internal sealed class EngineHandle : SafeHandle
{
    /// <summary>Creates an empty handle; the marshaller or <c>SetHandle</c> fills it.</summary>
    public EngineHandle()
        : base(IntPtr.Zero, ownsHandle: true)
    {
    }

    /// <summary>Wraps a pointer returned by <c>cra_engine_create</c>.</summary>
    public EngineHandle(IntPtr engine)
        : this() => SetHandle(engine);

    /// <inheritdoc />
    public override bool IsInvalid => handle == IntPtr.Zero;

    /// <inheritdoc />
    protected override bool ReleaseHandle()
    {
        NativeMethods.EngineDestroy(handle);
        return true;
    }
}

/// <summary>Owns a native sound and destroys it exactly once.</summary>
internal sealed class SoundHandle : SafeHandle
{
    /// <summary>Creates an empty handle; the marshaller or <c>SetHandle</c> fills it.</summary>
    public SoundHandle()
        : base(IntPtr.Zero, ownsHandle: true)
    {
    }

    /// <summary>Wraps a pointer returned by <c>cra_sound_load</c>.</summary>
    public SoundHandle(IntPtr sound)
        : this() => SetHandle(sound);

    /// <inheritdoc />
    public override bool IsInvalid => handle == IntPtr.Zero;

    /// <inheritdoc />
    protected override bool ReleaseHandle()
    {
        NativeMethods.SoundDestroy(handle);
        return true;
    }
}

using CueRoster.Application.Playback;
using CueRoster.Audio.Native;

namespace CueRoster.Audio;

/// <summary><see cref="IAudioOutputFactory"/> that opens miniaudio engines.</summary>
public sealed class MiniaudioOutputFactory : IAudioOutputFactory
{
    /// <summary>Creates the factory and makes sure the native library can be found.</summary>
    public MiniaudioOutputFactory() => NativeLibraryResolver.EnsureRegistered();

    /// <inheritdoc />
    public IAudioOutput Open(int? deviceIndex)
    {
        NativeMethods.Check(NativeMethods.EngineCreate(deviceIndex ?? -1, out var engine), "Opening the sound output");
        return new MiniaudioOutput(new EngineHandle(engine));
    }
}

/// <summary>
/// One miniaudio engine: a single sound device with its own mixer. Clips
/// loaded from it play on that device.
/// </summary>
internal sealed class MiniaudioOutput(EngineHandle engine) : IAudioOutput
{
    /// <inheritdoc />
    public IAudioClip Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ObjectDisposedException.ThrowIf(engine.IsClosed, this);
        return FfmpegFallback.Read(path, file =>
        {
            NativeMethods.Check(NativeMethods.SoundLoad(engine, file, out var sound), $"Loading '{Path.GetFileName(path)}'");
            return new MiniaudioClip(new SoundHandle(sound));
        });
    }

    /// <inheritdoc />
    public bool IsAvailable => !engine.IsClosed && NativeMethods.EngineIsRunning(engine) != 0;

    /// <inheritdoc />
    public void SetEqualizer(Equalizer equalizer)
    {
        ArgumentNullException.ThrowIfNull(equalizer);
        NativeMethods.Check(
            NativeMethods.EngineSetEq(engine, (float)equalizer.Low, (float)equalizer.Mid, (float)equalizer.High), "Setting the equaliser");
    }

    /// <inheritdoc />
    public void SetMasterVolume(float volume) =>
        NativeMethods.Check(NativeMethods.EngineSetMasterVolume(engine, Math.Max(0f, volume)), "Setting the master volume");

    /// <inheritdoc />
    public unsafe AudioLevels ReadLevels()
    {
        if (engine.IsClosed)
        {
            return AudioLevels.Silent;
        }

        var peak = stackalloc float[2];
        var rms = stackalloc float[2];
        NativeMethods.Check(NativeMethods.EngineLevels(engine, peak, rms), "Reading the levels");
        return new AudioLevels(peak[0], peak[1], rms[0], rms[1]);
    }

    /// <summary>Stops everything on this device and releases it.</summary>
    public void Dispose() => engine.Dispose();
}

/// <summary>A music file streamed from disk through a miniaudio sound.</summary>
internal sealed class MiniaudioClip(SoundHandle sound) : IAudioClip
{
    /// <inheritdoc />
    public TimeSpan Length
    {
        get
        {
            NativeMethods.Check(NativeMethods.SoundLength(sound, out var ms), "Reading the length");
            return TimeSpan.FromMilliseconds(ms);
        }
    }

    /// <inheritdoc />
    public TimeSpan Position
    {
        get
        {
            NativeMethods.Check(NativeMethods.SoundPosition(sound, out var ms), "Reading the position");
            return TimeSpan.FromMilliseconds(ms);
        }
    }

    /// <inheritdoc />
    public bool IsPlaying => NativeMethods.SoundIsPlaying(sound) != 0;

    /// <inheritdoc />
    public bool HasEnded => NativeMethods.SoundAtEnd(sound) != 0;

    /// <inheritdoc />
    public void Play() => NativeMethods.Check(NativeMethods.SoundStart(sound), "Starting playback");

    /// <inheritdoc />
    public void Pause() => NativeMethods.Check(NativeMethods.SoundStop(sound), "Pausing playback");

    /// <inheritdoc />
    public void Seek(TimeSpan position) =>
        NativeMethods.Check(NativeMethods.SoundSeek(sound, ToMs(position)), "Seeking");

    /// <inheritdoc />
    public void SetVolume(float volume) =>
        NativeMethods.Check(NativeMethods.SoundSetVolume(sound, Math.Max(0f, volume)), "Setting the volume");

    /// <inheritdoc />
    public void FadeTo(float volume, TimeSpan duration) =>
        NativeMethods.Check(NativeMethods.SoundFade(sound, -1f, Math.Max(0f, volume), ToMs(duration)), "Fading");

    /// <inheritdoc />
    public void FadeFrom(float from, float volume, TimeSpan duration) =>
        NativeMethods.Check(NativeMethods.SoundFade(sound, Math.Max(0f, from), Math.Max(0f, volume), ToMs(duration)), "Fading");

    /// <summary>Stops and releases the sound.</summary>
    public void Dispose() => sound.Dispose();

    /// <summary>Converts to whole milliseconds; negative times count as zero.</summary>
    private static ulong ToMs(TimeSpan time) => (ulong)Math.Max(0, (long)time.TotalMilliseconds);
}

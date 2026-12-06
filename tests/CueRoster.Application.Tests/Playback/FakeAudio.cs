using CueRoster.Application.Persistence;
using CueRoster.Application.Playback;

namespace CueRoster.Application.Tests.Playback;

/// <summary>A media store that "has" every file except those listed as missing.</summary>
internal sealed class FakeMediaStore : IMediaStore
{
    public HashSet<string> Missing { get; } = [];

    public bool Contains(string contentHash) => !Missing.Contains(contentHash);

    public string? FindPath(string contentHash) => Contains(contentHash) ? $"media/{contentHash}" : null;

    public Task<string> AddAsync(Stream content, string extension, CancellationToken cancellationToken) =>
        throw new NotSupportedException();
}

/// <summary>A sound output that makes no sound and lets tests move the play position by hand.</summary>
internal sealed class FakeAudio : IAudioOutputFactory, IAudioOutput
{
    public List<FakeClip> Clips { get; } = [];

    public int OpenCount { get; private set; }

    public int? LastDevice { get; private set; }

    /// <summary>Whether the open device still plays; set to false to "unplug" it.</summary>
    public bool IsAvailable { get; set; } = true;

    /// <summary>Whether opening fails, as with no sound card at all.</summary>
    public bool OpenFails { get; set; }

    /// <summary>The clips not yet disposed.</summary>
    public IEnumerable<FakeClip> Live => Clips.Where(c => !c.Disposed);

    /// <summary>The clip that is playing; fails if not exactly one plays.</summary>
    public FakeClip Playing => Assert.Single(Clips, c => c.IsPlaying && !c.Disposed);

    public IAudioOutput Open(int? deviceIndex)
    {
        if (OpenFails)
        {
            throw new AudioException("No device.");
        }

        OpenCount++;
        LastDevice = deviceIndex;
        IsAvailable = true;
        return this;
    }

    /// <summary>The equaliser last set on the output.</summary>
    public Equalizer? Equalizer { get; private set; }

    /// <summary>The master volume last set on the output.</summary>
    public float? MasterVolume { get; private set; }

    /// <summary>The levels the next read returns.</summary>
    public AudioLevels Levels { get; set; } = AudioLevels.Silent;

    public void SetEqualizer(Equalizer equalizer) => Equalizer = equalizer;

    public void SetMasterVolume(float volume) => MasterVolume = volume;

    public AudioLevels ReadLevels() => Levels;

    public IAudioClip Load(string path)
    {
        var clip = new FakeClip(path);
        Clips.Add(clip);
        return clip;
    }

    public void Dispose()
    {
    }
}

/// <summary>A clip whose position only changes when the test says so.</summary>
internal sealed class FakeClip(string path) : IAudioClip
{
    public string Path { get; } = path;

    public TimeSpan Length { get; set; } = TimeSpan.FromMinutes(10);

    public TimeSpan Position { get; set; }

    public bool IsPlaying { get; private set; }

    public bool HasEnded => Position >= Length;

    public float Volume { get; private set; } = 1f;

    public float? FadeTarget { get; private set; }

    /// <summary>Where the last fade that set its own start began (as miniaudio, the level multiplies Volume).</summary>
    public float? FadeStart { get; private set; }

    public bool Disposed { get; private set; }

    public void Play() => IsPlaying = true;

    public void Pause() => IsPlaying = false;

    public void Seek(TimeSpan position) => Position = position;

    public void SetVolume(float volume) => Volume = volume;

    public void FadeTo(float volume, TimeSpan duration) => FadeTarget = volume;

    public void FadeFrom(float from, float volume, TimeSpan duration) => (FadeStart, FadeTarget) = (from, volume);

    public void Dispose()
    {
        Disposed = true;
        IsPlaying = false;
    }
}

/// <summary>A loudness meter that returns a fixed measurement for every file.</summary>
internal sealed class FakeLoudnessMeter : ILoudnessMeter
{
    public CueRoster.Domain.Music.Loudness? Result { get; set; } = new(-8.0, 0.99);

    public int Calls { get; private set; }

    public CueRoster.Domain.Music.Loudness? Measure(string path)
    {
        Calls++;
        return Result;
    }
}

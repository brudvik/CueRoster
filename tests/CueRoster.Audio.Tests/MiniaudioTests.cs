using CueRoster.Application;
using CueRoster.Application.Messaging;
using CueRoster.Application.Music;
using CueRoster.Application.Persistence;
using CueRoster.Application.Playback;
using CueRoster.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace CueRoster.Audio.Tests;

/// <summary>
/// Runs the real native library. Playback uses the system default device;
/// on machines without sound hardware (build servers) miniaudio falls back to
/// a silent "null" device, so these tests run everywhere.
/// </summary>
public sealed class MiniaudioTests : IDisposable
{
    // Lengths are computed from sample counts; allow a few milliseconds of rounding.
    private static readonly TimeSpan Tolerance = TimeSpan.FromMilliseconds(5);

    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Probe_reads_the_length_of_a_file_with_Norwegian_characters_in_its_name()
    {
        var path = _temp.Combine("Lydprøve æøå – Nordlys.wav");
        TestSound.WriteWav(path, TimeSpan.FromMilliseconds(1500));

        var length = new MiniaudioProbe().GetDuration(path);

        Assert.InRange(length, TimeSpan.FromMilliseconds(1500) - Tolerance, TimeSpan.FromMilliseconds(1500) + Tolerance);
    }

    [Fact]
    public void Probe_rejects_a_file_that_is_not_audio()
    {
        var path = _temp.Combine("notes.mp3");
        File.WriteAllText(path, "this is not music");

        Assert.Throws<AudioException>(() => new MiniaudioProbe().GetDuration(path));
    }

    [Fact]
    public void Device_list_can_be_read()
    {
        var devices = new MiniaudioDevices().GetPlaybackDevices();

        Assert.All(devices, name => Assert.False(string.IsNullOrWhiteSpace(name)));
    }

    [Fact]
    public void A_clip_can_be_loaded_sought_played_and_paused()
    {
        var path = _temp.Combine("tone.wav");
        TestSound.WriteWav(path, TimeSpan.FromSeconds(3));
        using var output = new MiniaudioOutputFactory().Open(deviceIndex: null);
        Assert.True(output.IsAvailable); // a running device; false once unplugged
        using var clip = output.Load(path);

        Assert.InRange(clip.Length, TimeSpan.FromSeconds(3) - Tolerance, TimeSpan.FromSeconds(3) + Tolerance);
        Assert.False(clip.IsPlaying);

        clip.Seek(TimeSpan.FromSeconds(1));
        Assert.InRange(clip.Position, TimeSpan.FromMilliseconds(990), TimeSpan.FromMilliseconds(1010));

        clip.SetVolume(0f); // keep the test silent on a real sound card
        clip.Play();
        Assert.True(clip.IsPlaying);

        clip.Pause();
        Assert.False(clip.IsPlaying);
        Assert.False(clip.HasEnded);
    }

    [Fact]
    public void Loading_a_missing_file_fails_clearly()
    {
        using var output = new MiniaudioOutputFactory().Open(deviceIndex: null);

        Assert.Throws<AudioException>(() => output.Load(_temp.Combine("missing.wav")));
    }

    [Fact]
    public async Task Import_stores_the_file_and_reads_its_length()
    {
        var services = new ServiceCollection()
            .AddCueRosterApplication()
            .AddCueRosterInfrastructure(_temp.Combine("media"))
            .AddCueRosterAudio()
            .BuildServiceProvider();
        var source = _temp.Combine("Fjordbyen – inngang.wav");
        TestSound.WriteWav(source, TimeSpan.FromSeconds(2));

        var asset = await services.GetRequiredService<IDispatcher>().SendAsync(new ImportAudio(source));

        Assert.Equal("Fjordbyen – inngang.wav", asset.FileName);
        Assert.InRange(asset.Duration, TimeSpan.FromSeconds(2) - Tolerance, TimeSpan.FromSeconds(2) + Tolerance);
        Assert.True(services.GetRequiredService<IMediaStore>().Contains(asset.ContentHash));
    }
}

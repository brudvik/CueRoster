using CueRoster.Application.Playback;

namespace CueRoster.Audio.Tests;

/// <summary>The native master bus and waveform.</summary>
public sealed class MixerTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void A_waveform_shows_where_the_music_is()
    {
        var path = _temp.Combine("vårsang.wav");
        TestSound.WriteWav(path, TimeSpan.FromSeconds(2), silenceBefore: TimeSpan.FromSeconds(2));

        var peaks = new MiniaudioWaveformReader().Read(path, 100);

        Assert.NotNull(peaks);
        Assert.Equal(100, peaks.Length);
        Assert.All(peaks[..45], p => Assert.True(p < 0.01f));   // the silent first half
        Assert.All(peaks[55..], p => Assert.True(p > 0.1f));    // the tone
    }

    [Fact]
    public void A_file_that_is_not_audio_has_no_waveform()
    {
        var path = _temp.Combine("notes.mp3");
        File.WriteAllText(path, "this is not music");

        Assert.Null(new MiniaudioWaveformReader().Read(path, 100));
    }

    [Fact]
    public void The_meters_measure_after_the_master_volume_and_equaliser()
    {
        var path = _temp.Combine("tone.wav");
        TestSound.WriteWav(path, TimeSpan.FromSeconds(3));
        using var output = new MiniaudioOutputFactory().Open(deviceIndex: null);
        output.SetEqualizer(new Equalizer(-6, 3, -12));
        output.SetMasterVolume(0.01f);      // about -40 dB: quiet on a real sound card
        using var clip = output.Load(path);
        clip.Play();

        var levels = AudioLevels.Silent;
        for (var i = 0; i < 40 && levels.PeakLeft == 0; i++)
        {
            Thread.Sleep(50);
            levels = output.ReadLevels();
        }

        Assert.InRange(levels.PeakLeft, 0.0001f, 0.03f);
        Assert.InRange(levels.RmsLeft, 0.00005f, levels.PeakLeft);
        clip.Pause();
    }
}

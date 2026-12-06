using CueRoster.Application.Playback;
using CueRoster.Domain;

namespace CueRoster.Application.Tests.Playback;

/// <summary>The chime the settings play to check which output is which.</summary>
public sealed class TestToneTests
{
    private readonly TestHost _host = new();

    [Fact]
    public async Task The_chime_plays_on_the_named_output()
    {
        await _host.Send(new PlayTestTone("USB Audio"));

        Assert.Equal(1, _host.Sound.LastDevice);
        Assert.True(Assert.Single(_host.Sound.Clips).IsPlaying);
    }

    [Fact]
    public async Task No_name_plays_on_the_system_default()
    {
        await _host.Send(new PlayTestTone(null));

        Assert.Null(_host.Sound.LastDevice);
    }

    [Fact]
    public async Task An_output_that_is_not_plugged_in_is_refused_rather_than_the_default_used()
    {
        // Falling back to the default could put the chime on the hall's speakers.
        var error = await Assert.ThrowsAsync<DomainException>(() => _host.Send(new PlayTestTone("Gone")));

        Assert.Equal(DomainErrorCode.NotFound, error.Code);
        Assert.Equal(0, _host.Sound.OpenCount);
    }

    [Fact]
    public void The_chime_is_a_short_mono_wav()
    {
        var bytes = PlayTestToneHandler.Chime();

        Assert.Equal("RIFF"u8.ToArray(), bytes[..4]);
        Assert.Equal("WAVE"u8.ToArray(), bytes[8..12]);
        Assert.Equal(1, BitConverter.ToInt16(bytes, 22));                  // mono
        var seconds = BitConverter.ToInt32(bytes, 40) / 2.0 / 44100;
        Assert.InRange(seconds, 0.5, 2.0);
    }
}

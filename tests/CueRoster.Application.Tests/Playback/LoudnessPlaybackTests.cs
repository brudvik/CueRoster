using CueRoster.Application.Events;
using CueRoster.Application.Favorites;
using CueRoster.Application.Music;
using CueRoster.Application.Playback;
using CueRoster.Application.Settings;
using CueRoster.Domain.Music;

namespace CueRoster.Application.Tests.Playback;

/// <summary>Measured music plays at the common loudness; older music is measured afterwards.</summary>
public sealed class LoudnessPlaybackTests
{
    private readonly TestHost _host = new();

    [Fact]
    public async Task A_measured_favorite_plays_at_the_common_loudness()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        var asset = TestHost.Audio(60) with { Loudness = Loudness.Create(-8, 1.0) };
        var favorite = await _host.Send(new AddFavorite("Pause", asset));

        await _host.Send(new PlayFavorite(favorite));

        Assert.Equal((float)Math.Pow(10, -6.0 / 20), _host.Sound.Playing.Volume, 4);
    }

    [Fact]
    public async Task With_normalising_off_music_plays_as_mastered()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        await _host.Send(new SetNormalizeLoudness(false));
        var asset = TestHost.Audio(60) with { Loudness = Loudness.Create(-8, 1.0) };
        var favorite = await _host.Send(new AddFavorite("Pause", asset));

        await _host.Send(new PlayFavorite(favorite));

        Assert.Equal(1f, _host.Sound.Playing.Volume);
        Assert.False(_host.Settings.Current.NormalizeLoudness);
    }

    [Fact]
    public async Task Music_from_older_files_is_measured_and_applied()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        await _host.Send(new AddFavorite("Pause", TestHost.Audio(60)));

        var results = await _host.Query(new MeasureMissingLoudness());
        var applied = await _host.Send(new ApplyLoudness(results));

        Assert.Equal(1, applied);
        Assert.NotNull(_host.Session.RequireCurrent().Favorites[0].Asset.Loudness);
        Assert.Empty(await _host.Query(new MeasureMissingLoudness()));
    }
}

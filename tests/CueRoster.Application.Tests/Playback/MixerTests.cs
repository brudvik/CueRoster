using CueRoster.Application.Events;
using CueRoster.Application.Playback;
using CueRoster.Application.Queries;
using CueRoster.Application.Scheduling;
using CueRoster.Application.Settings;
using CueRoster.Application.Teams;
using CueRoster.Application.Venues;

namespace CueRoster.Application.Tests.Playback;

/// <summary>A waveform reader that returns a ramp and counts the files it decodes.</summary>
internal sealed class FakeWaveforms : IWaveformReader
{
    public int Reads { get; private set; }

    public float[]? Read(string path, int buckets)
    {
        Reads++;
        return [.. Enumerable.Range(0, buckets).Select(i => i / (float)buckets)];
    }
}

/// <summary>Equaliser, master volume, levels, waveform and seeking.</summary>
public sealed class MixerTests
{
    private readonly TestHost _host = new();

    private async Task StartMusic()
    {
        await _host.Send(new CreateEvent("Vårstevnet", null));
        var zone = await _host.Send(new AddZone(await _host.Send(new AddHall("Hall A")), "Sone 1"));
        var entry = await _host.Send(new AddEntry(await _host.Send(new RegisterTeam("Fjordbyen", null)), "Show", null, null));
        var track = await _host.Send(new AttachTrack(entry, "Show", TestHost.Audio(120), null));
        await _host.Send(new TrimTrack(entry, track, TimeSpan.FromSeconds(10), null));
        await _host.Send(new ScheduleEntry(zone, entry, null));
        await _host.Send(new SelectPlaybackZone(zone));
        await _host.Send(new Go());
    }

    [Fact]
    public async Task The_mixer_is_clamped_applied_to_the_output_and_saved()
    {
        await StartMusic();

        await _host.Send(new SetMixer(new Equalizer(-30, 2.26, double.NaN), 5));

        Assert.Equal(new Equalizer(-12, 2.5, 0), _host.Sound.Equalizer);
        Assert.Equal(2f, _host.Sound.MasterVolume);
        var saved = await _host.Query(new GetMachineSettings());
        Assert.Equal((new Equalizer(-12, 2.5, 0), 2.0), (saved.Equalizer, saved.MasterVolume));
    }

    [Fact]
    public async Task A_new_output_gets_the_mixer_too()
    {
        await _host.Send(new SetMixer(new Equalizer(3, 0, -3), 0.5));

        await StartMusic();

        Assert.Equal((new Equalizer(3, 0, -3), 0.5f), (_host.Sound.Equalizer, _host.Sound.MasterVolume));
    }

    [Fact]
    public async Task Levels_come_from_the_output_and_are_silent_without_one()
    {
        Assert.Equal(AudioLevels.Silent, await _host.Query(new GetOutputLevels()));
        await StartMusic();
        _host.Sound.Levels = new AudioLevels(0.9f, 0.8f, 0.3f, 0.2f);
        _host.Clock.Advance(TimeSpan.FromMilliseconds(40));

        Assert.Equal(0.9f, (await _host.Query(new GetOutputLevels())).PeakLeft);
    }

    [Fact]
    public async Task Readers_close_together_share_one_reading_so_neither_misses_the_music()
    {
        await StartMusic();
        _host.Clock.Advance(TimeSpan.FromMilliseconds(40));
        _host.Sound.Levels = new AudioLevels(0.9f, 0.8f, 0.3f, 0.2f);
        var meters = await _host.Query(new GetOutputLevels());

        _host.Sound.Levels = AudioLevels.Silent;            // the output started collecting again
        _host.Clock.Advance(TimeSpan.FromMilliseconds(10));
        var hallScreen = await _host.Query(new GetOutputLevels());

        Assert.Equal(meters, hallScreen);
    }

    [Fact]
    public async Task The_waveform_of_what_plays_is_read_once()
    {
        await StartMusic();
        var media = (await _host.Query(new GetPlaybackStatus())).Media!;
        Assert.Equal((TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(120)), (media.Start, media.FileLength));

        var first = await _host.Query(new GetWaveform(media.ContentHash));
        var second = await _host.Query(new GetWaveform(media.ContentHash));

        Assert.Equal(WaveformCache.Buckets, first!.Length);
        Assert.Same(first, second);
        Assert.Equal(1, _host.Waveforms.Reads);
    }

    [Fact]
    public async Task Seeking_moves_inside_the_track_from_its_start_point()
    {
        await StartMusic();

        await _host.Send(new SeekPlayback(TimeSpan.FromSeconds(30)));
        Assert.Equal(TimeSpan.FromSeconds(40), _host.Sound.Playing.Position);

        await _host.Send(new SeekPlayback(TimeSpan.FromSeconds(-5)));
        Assert.Equal(TimeSpan.FromSeconds(10), _host.Sound.Playing.Position);
    }
}

using CueRoster.Application.Messaging;
using CueRoster.Application.Persistence;
using CueRoster.Application.Playback;
using CueRoster.Application.Tests.Playback;
using CueRoster.Application.Session;
using CueRoster.Domain.Music;
using Microsoft.Extensions.DependencyInjection;

namespace CueRoster.Application.Tests;

/// <summary>A clock that stands still until told to move, so log times are predictable.</summary>
internal sealed class FixedClock(DateTimeOffset start) : TimeProvider
{
    private DateTimeOffset _now = start;

    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

    public override DateTimeOffset GetUtcNow() => _now;

    public void Advance(TimeSpan by) => _now += by;
}

/// <summary>The application layer wired up as in the real app, with a fixed clock.</summary>
internal sealed class TestHost
{
    /// <summary>The names remembered on this "computer".</summary>
    public MemoryNameStore Names { get; } = new();

    /// <summary>Draws a fixed waveform and counts how often a file is decoded.</summary>
    public FakeWaveforms Waveforms { get; } = new();

    public static readonly DateTimeOffset Start = new(2027, 3, 13, 9, 58, 0, TimeSpan.Zero);

    private static int _hashCounter;

    public TestHost(MemoryRecoveryStore? recovery = null)
    {
        Recovery = recovery ?? new MemoryRecoveryStore();
        var provider = new ServiceCollection()
            .AddSingleton<TimeProvider>(Clock)
            .AddSingleton<IMediaStore>(Media)
            .AddSingleton<IAudioOutputFactory>(Sound)
            .AddSingleton<IAudioDevices>(Devices)
            .AddSingleton<ILoudnessMeter>(Meter)
            .AddSingleton<IWaveformReader>(Waveforms)
            .AddSingleton<CueRoster.Application.Settings.IMachineSettingsStore>(Settings)
            .AddSingleton<IRecoveryStore>(Recovery)
            .AddSingleton<CueRoster.Application.Settings.INameMemoryStore>(Names)
            .AddSingleton<CueRoster.Application.Updates.IAppUpdater>(Updater)
            .AddCueRosterApplication()
            .BuildServiceProvider();

        Dispatcher = provider.GetRequiredService<IDispatcher>();
        Session = provider.GetRequiredService<IEventSession>();
        Player = provider.GetRequiredService<ShowPlayer>();
        Preview = provider.GetRequiredService<PreviewPlayer>();
    }

    public FixedClock Clock { get; } = new(Start);

    public IDispatcher Dispatcher { get; }

    public IEventSession Session { get; }

    public FakeMediaStore Media { get; } = new();

    public FakeAudio Sound { get; } = new();

    public FakeDevices Devices { get; } = new();

    public MemorySettingsStore Settings { get; } = new();

    public FakeLoudnessMeter Meter { get; } = new();

    public MemoryRecoveryStore Recovery { get; }

    public FakeUpdater Updater { get; } = new();

    public ShowPlayer Player { get; }

    public PreviewPlayer Preview { get; }

    public Task<T> Send<T>(ICommand<T> command) => Dispatcher.SendAsync(command);

    public Task<T> Query<T>(IQuery<T> query) => Dispatcher.QueryAsync(query);

    /// <summary>Creates an audio asset with a unique hash and the given length in seconds.</summary>
    public static AudioAsset Audio(double seconds, string fileName = "music.mp3") =>
        new(
            Interlocked.Increment(ref _hashCounter).ToString("x64", System.Globalization.CultureInfo.InvariantCulture),
            fileName,
            TimeSpan.FromSeconds(seconds));
}

using CueRoster.Application.Playback;
using CueRoster.Application.Settings;

namespace CueRoster.Application.Tests.Playback;

/// <summary>Machine settings kept in memory for tests.</summary>
internal sealed class MemorySettingsStore : IMachineSettingsStore
{
    public MachineSettings Current { get; private set; } = MachineSettings.Default;

    public MachineSettings Load() => Current;

    public void Save(MachineSettings settings) => Current = settings;
}

/// <summary>A fixed list of sound outputs for tests.</summary>
internal sealed class FakeDevices : IAudioDevices
{
    public IReadOnlyList<string> GetPlaybackDevices() => ["Speakers", "USB Audio"];
}

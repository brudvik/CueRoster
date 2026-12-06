using CueRoster.Application.Persistence;
using CueRoster.Application.Playback;
using CueRoster.Domain;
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
    /// <summary>The connected devices; tests remove one to "unplug" it.</summary>
    public List<string> Devices { get; } = ["Speakers", "USB Audio"];

    public IReadOnlyList<string> GetPlaybackDevices() => Devices;

    public int? GetDefaultPlaybackDevice() => 0; // "Speakers"
}

/// <summary>Recovery points kept in memory for tests.</summary>
internal sealed class MemoryRecoveryStore : IRecoveryStore
{
    public Dictionary<Guid, RecoveryPoint> Points { get; } = [];

    public void Save(RecoveryPoint point) => Points[point.Event.Id] = point;

    public IReadOnlyList<RecoveryPoint> LoadAll() => [.. Points.Values.OrderByDescending(p => p.SavedAt)];

    public void Delete(EventId evt) => Points.Remove(evt.Value);
}

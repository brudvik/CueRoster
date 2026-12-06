using CueRoster.Application.Playback;
using Microsoft.Extensions.DependencyInjection;

namespace CueRoster.Audio;

/// <summary>Registers the audio layer with a dependency injection container.</summary>
public static class DependencyInjection
{
    /// <summary>Adds the miniaudio-based probe, device list and output factory.</summary>
    /// <param name="services">The container to add to.</param>
    /// <returns>The same container, for chaining.</returns>
    public static IServiceCollection AddCueRosterAudio(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IAudioProbe, MiniaudioProbe>();
        services.AddSingleton<ILoudnessMeter, MiniaudioLoudnessMeter>();
        services.AddSingleton<IAudioDevices, MiniaudioDevices>();
        services.AddSingleton<IAudioOutputFactory, MiniaudioOutputFactory>();
        services.AddSingleton<IWaveformReader, MiniaudioWaveformReader>();
        services.AddSingleton<Application.Outputs.IMidiPortList, Midi.MidiPortList>();
        services.AddSingleton<IShowSignalOutput, Midi.MidiOutput>();
        services.AddSingleton<IShowSignalOutput, LtcOutput>();
        return services;
    }
}

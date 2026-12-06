using CueRoster.Application.Messaging;
using CueRoster.Application.Settings;
using CueRoster.Domain;

namespace CueRoster.Application.Playback;

/// <summary>
/// Plays a short two-note chime on a sound output, so the operator hears
/// which speakers or headphones an output is before the show.
/// </summary>
/// <param name="DeviceName">The output by name, or <see langword="null"/> for the system default.</param>
public sealed record PlayTestTone(string? DeviceName) : ICommand<Unit>;

/// <summary>Handles <see cref="PlayTestTone"/>.</summary>
/// <param name="factory">Opens the output.</param>
/// <param name="devices">Finds the output's number from its name.</param>
public sealed class PlayTestToneHandler(IAudioOutputFactory factory, IAudioDevices devices) : ICommandHandler<PlayTestTone, Unit>
{
    /// <summary>The longest the chime keeps its output open.</summary>
    public static readonly TimeSpan MaxLength = TimeSpan.FromSeconds(3);

    private const int SampleRate = 44100;

    // Written once per run; the bytes never change, so a copy left by an
    // earlier run is simply replaced.
    private static readonly Lazy<string> ChimeFile = new(WriteChime);

    /// <inheritdoc />
    public Task<Unit> HandleAsync(PlayTestTone command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        // A named output that is not plugged in must not fall back to the
        // default: that may be the hall's speakers.
        var index = MachineSettingsHandler.ResolveDevice(devices, command.DeviceName);
        if (command.DeviceName is not null && index is null)
        {
            throw new DomainException(DomainErrorCode.NotFound, $"The sound output \"{command.DeviceName}\" is not connected.");
        }

        // Opened here, so a device that cannot play is reported to the
        // operator; it is closed in the background when the chime is done.
        var output = factory.Open(index);
        IAudioClip clip;
        try
        {
            output.SetMasterVolume(0.5f);
            clip = output.Load(ChimeFile.Value);
            clip.Play();
        }
        catch
        {
            output.Dispose();
            throw;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                var until = DateTime.UtcNow + MaxLength;
                while (!clip.HasEnded && DateTime.UtcNow < until)
                {
                    await Task.Delay(100, CancellationToken.None).ConfigureAwait(false);
                }
            }
            finally
            {
                clip.Dispose();
                output.Dispose();
            }
        }, CancellationToken.None);
        return Task.FromResult(Unit.Value);
    }

    /// <summary>Builds the chime as 16-bit mono WAV bytes: two soft notes, each fading out.</summary>
    /// <returns>The file's bytes.</returns>
    public static byte[] Chime()
    {
        double[] notes = [880.0, 660.0];
        var perNote = SampleRate * 2 / 5;
        var samples = new short[perNote * notes.Length];
        for (var n = 0; n < notes.Length; n++)
        {
            for (var i = 0; i < perNote; i++)
            {
                // A short attack and an exponential decay sound like a bell, not a beep.
                var t = (double)i / SampleRate;
                var envelope = Math.Min(1.0, i / 200.0) * Math.Exp(-5.0 * t);
                samples[(n * perNote) + i] = (short)(Math.Sin(2 * Math.PI * notes[n] * t) * envelope * 0.35 * short.MaxValue);
            }
        }

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        var dataBytes = samples.Length * 2;
        writer.Write("RIFF"u8);
        writer.Write(36 + dataBytes);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);              // PCM
        writer.Write((short)1);              // mono
        writer.Write(SampleRate);
        writer.Write(SampleRate * 2);        // bytes per second
        writer.Write((short)2);              // bytes per frame
        writer.Write((short)16);             // bits per sample
        writer.Write("data"u8);
        writer.Write(dataBytes);
        foreach (var sample in samples)
        {
            writer.Write(sample);
        }

        writer.Flush();
        return stream.ToArray();
    }

    private static string WriteChime()
    {
        var path = Path.Combine(Path.GetTempPath(), "cueroster-test-chime.wav");
        File.WriteAllBytes(path, Chime());
        return path;
    }
}

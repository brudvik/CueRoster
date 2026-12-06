using CueRoster.Application.Playback;
using CueRoster.Domain.Teams;

namespace CueRoster.Application.Outputs;

/// <summary>
/// Where this computer sends its show signals: lighting desks, mixers and
/// other equipment. Kept per computer, not in the event: several computers
/// on one network each play their own zone and talk to their own equipment.
/// </summary>
/// <param name="Osc">OSC receivers on the network.</param>
/// <param name="Midi">MIDI ports.</param>
/// <param name="Ltc">Timecode on a sound output.</param>
public sealed record ShowOutputs(IReadOnlyList<OscTarget> Osc, IReadOnlyList<MidiTarget> Midi, LtcSettings Ltc)
{
    /// <summary>The most receivers of one kind.</summary>
    public const int MaxTargets = 16;

    /// <summary>Gets the outputs of a computer that has set up none.</summary>
    public static ShowOutputs None { get; } = new([], [], LtcSettings.Off);

    /// <summary>Gets the outputs with every value in range, as read from a file someone may have edited.</summary>
    /// <returns>The tidied outputs.</returns>
    public ShowOutputs Clean() => new(
        [.. (Osc ?? []).Where(t => t is not null).Take(MaxTargets).Select(t => t.Clean())],
        [.. (Midi ?? []).Where(t => t is not null).Take(MaxTargets).Select(t => t.Clean())],
        (Ltc ?? LtcSettings.Off).Clean());

    internal static string Text(string? text, int max) =>
        new string((text ?? string.Empty).Where(c => !char.IsControl(c)).Take(max).ToArray()).Trim();
}

/// <summary>What every receiver has in common: a name, on or off, and which signals it takes.</summary>
public interface IOutputTarget
{
    /// <summary>Gets the receiver's identity.</summary>
    Guid Id { get; }

    /// <summary>Gets whether it receives signals.</summary>
    bool Enabled { get; }

    /// <summary>Gets whether it receives the show's moments (GO, track starts, fades) as well as cue points.</summary>
    bool AllSignals { get; }

    /// <summary>Gets the cue point kinds it receives; empty for every kind.</summary>
    IReadOnlyList<CueKind> Kinds { get; }
}

/// <summary>Whether a receiver takes a signal.</summary>
public static class OutputFilter
{
    /// <summary>Whether <paramref name="target"/> should receive <paramref name="signal"/>.</summary>
    /// <param name="target">The receiver.</param>
    /// <param name="signal">The signal.</param>
    /// <returns><see langword="true"/> when it should.</returns>
    public static bool Takes(this IOutputTarget target, ShowSignal signal)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(signal);
        if (signal.OnlyTarget is { } only)
        {
            return only == target.Id;   // a test goes to one receiver, on or off
        }

        if (!target.Enabled)
        {
            return false;
        }

        return signal.Kind == ShowSignalKind.CuePoint
            ? target.Kinds.Count == 0 || target.Kinds.Contains(signal.CueKind ?? CueKind.General)
            : target.AllSignals;
    }
}

/// <summary>An OSC receiver, such as a lighting desk, QLab or Bitfocus Companion.</summary>
/// <param name="Id">The receiver's identity.</param>
/// <param name="Name">What it is, such as "Lighting desk".</param>
/// <param name="Enabled">Whether it receives signals.</param>
/// <param name="Host">Its IP address or name; never a broadcast address.</param>
/// <param name="Port">Its UDP port.</param>
/// <param name="Prefix">The start of every address, such as "/cueroster" or "/hall-a", to tell computers apart.</param>
/// <param name="AllSignals">Whether it receives the show's moments as well as cue points.</param>
/// <param name="Kinds">The cue point kinds it receives; empty for every kind.</param>
/// <param name="CueAddress">
/// An extra address sent for a cue point with a value, in the receiver's own
/// language, such as "/eos/cue/1/{value}/fire" or "/cue/{value}/start".
/// {value}, {name}, {kind} and {zone} are filled in.
/// </param>
public sealed record OscTarget(
    Guid Id, string Name, bool Enabled, string Host, int Port, string Prefix, bool AllSignals, IReadOnlyList<CueKind> Kinds, string? CueAddress)
    : IOutputTarget
{
    /// <summary>The port most OSC receivers listen on by default.</summary>
    public const int DefaultPort = 8000;

    /// <summary>Gets a new receiver with sensible values.</summary>
    /// <param name="name">Its name.</param>
    /// <returns>The receiver, off until its address is filled in.</returns>
    public static OscTarget New(string name) => new(Guid.NewGuid(), name, false, "127.0.0.1", DefaultPort, "/cueroster", true, [], null);

    /// <summary>Gets the receiver with every value in range.</summary>
    /// <returns>The tidied receiver.</returns>
    public OscTarget Clean()
    {
        var prefix = ShowOutputs.Text(Prefix, 64).TrimEnd('/');
        return this with
        {
            Name = ShowOutputs.Text(Name, 60),
            Host = ShowOutputs.Text(Host, 253),
            Port = Math.Clamp(Port, 1, 65535),
            Prefix = prefix.StartsWith('/') ? prefix : "/" + prefix,
            Kinds = [.. (Kinds ?? []).Where(Enum.IsDefined).Distinct()],
            CueAddress = ShowOutputs.Text(CueAddress, 200) is { Length: > 0 } address ? address : null,
        };
    }
}

/// <summary>How a MIDI receiver is spoken to.</summary>
public enum MidiMode
{
    /// <summary>A note per moment and cue point: works with almost anything.</summary>
    Notes,

    /// <summary>MIDI Show Control: "GO cue 12" for a cue point with a cue number; the theatre standard.</summary>
    ShowControl,
}

/// <summary>A MIDI port, such as a USB interface to a lighting desk.</summary>
/// <param name="Id">The receiver's identity.</param>
/// <param name="Name">What it is.</param>
/// <param name="Enabled">Whether it receives signals.</param>
/// <param name="Port">The MIDI port's name.</param>
/// <param name="Mode">Notes or MIDI Show Control.</param>
/// <param name="Channel">The MIDI channel for notes, 1–16.</param>
/// <param name="BaseNote">The first note used for the show's moments (see the documentation).</param>
/// <param name="DeviceId">The MSC device id, 0–126, or 127 for all devices.</param>
/// <param name="CueList">The MSC cue list, if the desk needs one.</param>
/// <param name="AllSignals">Whether it receives the show's moments as well as cue points.</param>
/// <param name="Kinds">The cue point kinds it receives; empty for every kind.</param>
public sealed record MidiTarget(
    Guid Id, string Name, bool Enabled, string Port, MidiMode Mode, int Channel, int BaseNote, int DeviceId, string? CueList,
    bool AllSignals, IReadOnlyList<CueKind> Kinds) : IOutputTarget
{
    /// <summary>Gets a new receiver with sensible values.</summary>
    /// <param name="name">Its name.</param>
    /// <param name="port">The MIDI port.</param>
    /// <returns>The receiver, off until checked.</returns>
    public static MidiTarget New(string name, string port) => new(Guid.NewGuid(), name, false, port, MidiMode.Notes, 1, 60, 127, null, true, []);

    /// <summary>Gets the receiver with every value in range.</summary>
    /// <returns>The tidied receiver.</returns>
    public MidiTarget Clean() => this with
    {
        Name = ShowOutputs.Text(Name, 60),
        Port = ShowOutputs.Text(Port, 120),
        Mode = Enum.IsDefined(Mode) ? Mode : MidiMode.Notes,
        Channel = Math.Clamp(Channel, 1, 16),
        BaseNote = Math.Clamp(BaseNote, 0, 100),
        DeviceId = Math.Clamp(DeviceId, 0, 127),
        CueList = ShowOutputs.Text(CueList, 16) is { Length: > 0 } list ? list : null,
        Kinds = [.. (Kinds ?? []).Where(Enum.IsDefined).Distinct()],
    };
}

/// <summary>Linear timecode (LTC) on a sound output, for desks that run their own cue list on time.</summary>
/// <param name="Enabled">Whether timecode is sent.</param>
/// <param name="Device">The sound output it is sent on (preferably one used for nothing else).</param>
/// <param name="Fps">Frames per second: 24, 25 or 30.</param>
/// <param name="HourPerEntry">Whether each entry gets its own hour (the third team at 03:00:00:00), so a desk can keep one show per team.</param>
/// <param name="Level">The signal's level, from 0.05 to 1.</param>
public sealed record LtcSettings(bool Enabled, string? Device, int Fps, bool HourPerEntry, double Level)
{
    /// <summary>Gets timecode switched off, at 25 frames (Europe) and a moderate level.</summary>
    public static LtcSettings Off { get; } = new(false, null, 25, true, 0.5);

    /// <summary>Gets the settings with every value in range.</summary>
    /// <returns>The tidied settings.</returns>
    public LtcSettings Clean() => this with
    {
        Fps = Fps is 24 or 25 or 30 ? Fps : 25,
        Device = ShowOutputs.Text(Device, 200) is { Length: > 0 } device ? device : null,
        Level = double.IsFinite(Level) ? Math.Clamp(Level, 0.05, 1) : 0.5,
    };
}

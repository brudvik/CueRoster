using System.Globalization;
using System.Text;
using CueRoster.Application.Outputs;
using CueRoster.Application.Playback;
using CueRoster.Domain.Teams;

namespace CueRoster.Audio.Midi;

/// <summary>
/// The MIDI bytes for a show signal. In note mode each moment of the show
/// has its own note from the receiver's base note, and a cue point plays its
/// value as a note (0–127) or a note per kind. In MIDI Show Control mode a
/// cue point with a cue number becomes "GO cue n" for its kind of equipment.
/// The table is in docs/show-signals.md.
/// </summary>
public static class MidiMessages
{
    /// <summary>How far above the base note the cue point kinds start (the moments use the notes below it).</summary>
    public const int CueNoteOffset = 16;

    /// <summary>The moments of the show in note order from the base note.</summary>
    public static IReadOnlyList<ShowSignalKind> NoteOrder { get; } =
    [
        ShowSignalKind.EntryStarted, ShowSignalKind.TrackStarted, ShowSignalKind.FadeStarted, ShowSignalKind.TrackEnded,
        ShowSignalKind.EntryEnded, ShowSignalKind.Stopped, ShowSignalKind.HoldStarted, ShowSignalKind.WaitStarted,
        ShowSignalKind.BreakStarted, ShowSignalKind.FavoriteStarted, ShowSignalKind.Test, ShowSignalKind.Paused, ShowSignalKind.Resumed,
        ShowSignalKind.Seeked,
    ];

    /// <summary>Gets the messages to send to <paramref name="target"/> for <paramref name="signal"/>.</summary>
    /// <param name="target">The receiver.</param>
    /// <param name="signal">The signal.</param>
    /// <returns>The messages, each complete; none when the signal means nothing to the receiver.</returns>
    public static IReadOnlyList<byte[]> For(MidiTarget target, ShowSignal signal)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(signal);

        // MIDI has no way to mark a rehearsal, and a GO on a desk (or pyro) is real: rehearsals stay off MIDI.
        if (signal.IsRehearsal)
        {
            return [];
        }

        if (target.Mode == MidiMode.ShowControl && signal.Kind != ShowSignalKind.Test)
        {
            return signal is { Kind: ShowSignalKind.CuePoint, Value: { } value } && IsCueNumber(value)
                ? [ShowControlGo(target.DeviceId, CommandFormat(signal.CueKind), value, target.CueList)]
                : [];
        }

        var note = signal.Kind == ShowSignalKind.CuePoint
            ? int.TryParse(signal.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var given) && given <= 127
                ? given
                : target.BaseNote + CueNoteOffset + (int)(signal.CueKind ?? CueKind.General)
            : NoteOrder.ToList().IndexOf(signal.Kind) is var index and >= 0 ? target.BaseNote + index : -1;
        return note is < 0 or > 127 ? [] : [NoteOn(target.Channel, note, 127), NoteOff(target.Channel, note)];
    }

    /// <summary>A note on.</summary>
    /// <param name="channel">The channel, 1–16.</param>
    /// <param name="note">The note, 0–127.</param>
    /// <param name="velocity">The velocity, 1–127.</param>
    /// <returns>The three bytes.</returns>
    public static byte[] NoteOn(int channel, int note, int velocity) => [(byte)(0x90 | (channel - 1)), (byte)note, (byte)velocity];

    /// <summary>A note off.</summary>
    /// <param name="channel">The channel, 1–16.</param>
    /// <param name="note">The note, 0–127.</param>
    /// <returns>The three bytes.</returns>
    public static byte[] NoteOff(int channel, int note) => [(byte)(0x80 | (channel - 1)), (byte)note, 0];

    /// <summary>
    /// MIDI Show Control GO: F0 7F device 02 format 01 cue [00 list] F7, the
    /// cue number and list in ASCII digits and points.
    /// </summary>
    /// <param name="deviceId">The device id, 0–127 (127 for all).</param>
    /// <param name="commandFormat">The kind of equipment, such as 0x01 for lighting.</param>
    /// <param name="cue">The cue number, such as "12.5".</param>
    /// <param name="list">The cue list, if any.</param>
    /// <returns>The system exclusive message.</returns>
    public static byte[] ShowControlGo(int deviceId, byte commandFormat, string cue, string? list)
    {
        var bytes = new List<byte> { 0xF0, 0x7F, (byte)deviceId, 0x02, commandFormat, 0x01 };
        bytes.AddRange(Encoding.ASCII.GetBytes(cue));
        if (list is { Length: > 0 } && IsCueNumber(list))
        {
            bytes.Add(0x00);
            bytes.AddRange(Encoding.ASCII.GetBytes(list));
        }

        bytes.Add(0xF7);
        return [.. bytes];
    }

    /// <summary>The MSC command format for a cue point's kind of equipment.</summary>
    /// <param name="kind">The kind.</param>
    /// <returns>Lighting 0x01, sound 0x10, video 0x30, pyro (effects) 0x60, otherwise all types 0x7F.</returns>
    public static byte CommandFormat(CueKind? kind) => kind switch
    {
        CueKind.Light => 0x01,
        CueKind.Sound => 0x10,
        CueKind.Video => 0x30,
        CueKind.Effect => 0x60,
        _ => 0x7F,
    };

    /// <summary>Whether a text can be an MSC cue number: digits and points, at most 9 characters.</summary>
    private static bool IsCueNumber(string text) => text.Length is > 0 and <= 9 && text.All(c => char.IsAsciiDigit(c) || c == '.');
}

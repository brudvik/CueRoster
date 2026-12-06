using CueRoster.Application.Outputs;
using CueRoster.Application.Playback;
using CueRoster.Audio.Midi;
using CueRoster.Domain.Teams;

namespace CueRoster.Audio.Tests;

/// <summary>The bytes sent to MIDI receivers, and the layout of a timecode frame.</summary>
public sealed class ShowOutputTests
{
    private static ShowSignal Signal(ShowSignalKind kind, CueKind? cueKind = null, string? value = null) =>
        new(kind, DateTimeOffset.Now, null, null, null, null, null, null) { CueKind = cueKind, Value = value };

    [Fact]
    public void Note_mode_plays_a_note_per_moment_and_a_cue_points_own_note()
    {
        var target = MidiTarget.New("Desk", "USB") with { Channel = 2, BaseNote = 60 };

        Assert.Equal([[0x91, 61, 127], [0x81, 61, 0]], MidiMessages.For(target, Signal(ShowSignalKind.TrackStarted)));
        Assert.Equal(36, MidiMessages.For(target, Signal(ShowSignalKind.CuePoint, CueKind.Light, "36"))[0][1]);
        Assert.Equal(60 + 16 + 1, MidiMessages.For(target, Signal(ShowSignalKind.CuePoint, CueKind.Light, "Blue"))[0][1]);
    }

    [Fact]
    public void A_rehearsal_never_reaches_midi()
    {
        var msc = MidiTarget.New("Eos", "USB") with { Mode = MidiMode.ShowControl };
        var rehearsal = Signal(ShowSignalKind.CuePoint, CueKind.Effect, "7") with { IsRehearsal = true };

        Assert.Empty(MidiMessages.For(msc, rehearsal));
        Assert.Empty(MidiMessages.For(MidiTarget.New("Notes", "USB"), rehearsal));
    }

    [Fact]
    public void Show_control_sends_go_with_the_cue_number_for_the_kind_of_equipment()
    {
        var target = MidiTarget.New("Eos", "USB") with { Mode = MidiMode.ShowControl, DeviceId = 1, CueList = "2" };

        var go = Assert.Single(MidiMessages.For(target, Signal(ShowSignalKind.CuePoint, CueKind.Light, "12.5")));

        Assert.Equal([0xF0, 0x7F, 1, 0x02, 0x01, 0x01, (byte)'1', (byte)'2', (byte)'.', (byte)'5', 0x00, (byte)'2', 0xF7], go);
        Assert.Empty(MidiMessages.For(target, Signal(ShowSignalKind.CuePoint, CueKind.Light, "Blue")));   // not a cue number
        Assert.Empty(MidiMessages.For(target, Signal(ShowSignalKind.TrackStarted)));
    }

    [Fact]
    public void A_timecode_frame_holds_the_time_in_bcd_the_sync_word_and_an_even_number_of_ones()
    {
        var bits = LtcOutput.FrameBits(25, 12, 34, 56, 17);

        static int Read(byte[] bits, int first, int count) => Enumerable.Range(0, count).Sum(i => bits[first + i] << i);
        Assert.Equal((7, 1), (Read(bits, 0, 4), Read(bits, 8, 2)));        // frames 17
        Assert.Equal((6, 5), (Read(bits, 16, 4), Read(bits, 24, 3)));      // seconds 56
        Assert.Equal((4, 3), (Read(bits, 32, 4), Read(bits, 40, 3)));      // minutes 34
        Assert.Equal((2, 1), (Read(bits, 48, 4), Read(bits, 56, 2)));      // hours 12
        Assert.Equal([0, 0, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 1], bits[64..]);
        Assert.Equal(0, bits.Sum(b => b) % 2);
    }

    [Fact]
    public void A_device_name_ends_at_its_terminator_not_at_the_end_of_the_buffer()
    {
        // The buffer is reused: "Speakers (Headset)" written over "Speakers (Realtek(R) Audio)".
        var buffer = new byte[64];
        System.Text.Encoding.UTF8.GetBytes("Speakers (Realtek(R) Audio)").CopyTo(buffer, 0);
        var shorter = System.Text.Encoding.UTF8.GetBytes("Speakers (Headset)");
        shorter.CopyTo(buffer, 0);
        buffer[shorter.Length] = 0;

        Assert.Equal("Speakers (Headset)", MiniaudioDevices.NameIn(buffer));
    }

    [Fact]
    public void A_mac_packet_list_holds_one_packet_sent_now()
    {
        var list = MacMidi.PacketList([0x91, 61, 127]);

        Assert.Equal([1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 3, 0, 0x91, 61, 127], list);
        Assert.Throws<ArgumentException>(() => MacMidi.PacketList([]));
    }

    [Fact]
    public void Listing_midi_ports_works_on_every_system()
    {
        // On a build server there are usually none; what matters is that the system's own MIDI library loads.
        Assert.NotNull(new MidiPortList().Names());
    }
}

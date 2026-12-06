using System.Net;
using System.Net.Sockets;
using System.Text;
using CueRoster.Application.Outputs;
using CueRoster.Application.Playback;
using CueRoster.Application.Settings;
using CueRoster.Domain.Teams;
using CueRoster.Infrastructure.Outputs;
using CueRoster.Infrastructure.Settings;

namespace CueRoster.Infrastructure.Tests;

/// <summary>OSC: the bytes on the wire, which receiver gets what, and a real send over UDP.</summary>
public sealed class OscOutputTests : IDisposable
{
    private readonly TempFolder _temp = new();

    public void Dispose() => _temp.Dispose();

    private static ShowSignal Cue(CueKind kind, string? value) =>
        new(ShowSignalKind.CuePoint, DateTimeOffset.Now, Guid.NewGuid(), null, null, null, "Fjordbyen", "Show", "Blue")
        {
            CueKind = kind, Value = value, ZoneName = "Sone 1", Machine = "PC-A",
        };

    [Fact]
    public void A_message_is_padded_to_four_bytes_with_big_endian_numbers()
    {
        var packet = OscEncoder.Encode("/a", "hi", 1, 1.5f);

        Assert.Equal(
            [(byte)'/', (byte)'a', 0, 0, (byte)',', (byte)'s', (byte)'i', (byte)'f', 0, 0, 0, 0, (byte)'h', (byte)'i', 0, 0, 0, 0, 0, 1, 0x3F, 0xC0, 0, 0],
            packet);
    }

    [Fact]
    public void A_receiver_takes_its_cue_kinds_and_a_test_meant_for_it_only()
    {
        var lights = OscTarget.New("Lights") with { Enabled = true, AllSignals = false, Kinds = [CueKind.Light] };
        var started = Cue(CueKind.Light, null) with { Kind = ShowSignalKind.TrackStarted };

        Assert.True(lights.Takes(Cue(CueKind.Light, null)));
        Assert.False(lights.Takes(Cue(CueKind.Effect, null)));
        Assert.False(lights.Takes(started));
        Assert.True((lights with { Enabled = false }).Takes(started with { Kind = ShowSignalKind.Test, OnlyTarget = lights.Id }));
        Assert.False(lights.Takes(started with { Kind = ShowSignalKind.Test, OnlyTarget = Guid.NewGuid() }));
    }

    [Fact]
    public void A_cue_with_a_value_also_goes_to_the_receivers_own_address()
    {
        var eos = OscTarget.New("Eos") with { Prefix = "/hall-a", CueAddress = "/eos/cue/1/{value}/fire" };

        var packets = OscOutput.PacketsFor(eos, Cue(CueKind.Light, "12.5"));

        Assert.StartsWith("/hall-a/cue/light\0", Encoding.UTF8.GetString(packets[0]), StringComparison.Ordinal);
        Assert.StartsWith("/eos/cue/1/12.5/fire\0", Encoding.UTF8.GetString(packets[1]), StringComparison.Ordinal);
        Assert.Single(OscOutput.PacketsFor(eos, Cue(CueKind.Light, null)));
        Assert.Equal("/rehearsal/cue/light", OscOutput.AddressOf(Cue(CueKind.Light, null) with { IsRehearsal = true }));
    }

    [Fact]
    public async Task Signals_arrive_at_a_receiver_on_this_computer()
    {
        using var receiver = new UdpClient(new IPEndPoint(IPAddress.Loopback, 0));
        var port = ((IPEndPoint)receiver.Client.LocalEndPoint!).Port;
        var store = new JsonMachineSettingsStore(Path.Combine(_temp.Path, "settings.json"));
        store.Save(MachineSettings.Default with
        {
            Outputs = ShowOutputs.None with { Osc = [OscTarget.New("Desk") with { Enabled = true, Port = port }] },
        });
        using var output = new OscOutput(new ShowOutputConfig(store));

        output.Send(Cue(CueKind.Light, "7"));
        var received = await receiver.ReceiveAsync().WaitAsync(TimeSpan.FromSeconds(5));

        Assert.StartsWith("/cueroster/cue/light\0", Encoding.UTF8.GetString(received.Buffer), StringComparison.Ordinal);
        Assert.Contains("PC-A", Encoding.UTF8.GetString(received.Buffer), StringComparison.Ordinal);
    }

    [Fact]
    public void Outputs_survive_saving_and_a_hand_edited_value_is_brought_into_range()
    {
        var path = Path.Combine(_temp.Path, "settings.json");
        var outputs = new ShowOutputs(
            [OscTarget.New("Desk") with { Port = 99999, Prefix = "hall-b/", Kinds = [CueKind.Light] }],
            [MidiTarget.New("MSC", "USB MIDI") with { Mode = MidiMode.ShowControl, Channel = 40 }],
            LtcSettings.Off with { Enabled = true, Fps = 29, Device = "USB" });

        new JsonMachineSettingsStore(path).Save(MachineSettings.Default with { Outputs = outputs });
        var loaded = new JsonMachineSettingsStore(path).Load().Outputs;

        Assert.Equal((65535, "/hall-b", CueKind.Light), (loaded.Osc[0].Port, loaded.Osc[0].Prefix, loaded.Osc[0].Kinds[0]));
        Assert.Equal((MidiMode.ShowControl, 16), (loaded.Midi[0].Mode, loaded.Midi[0].Channel));
        Assert.Equal((true, 25, "USB"), (loaded.Ltc.Enabled, loaded.Ltc.Fps, loaded.Ltc.Device));
    }

    [Fact]
    public void A_device_name_stored_with_the_rest_of_another_name_is_cut_at_its_end()
    {
        var path = Path.Combine(_temp.Path, "settings.json");
        File.WriteAllText(path, "{\"PreviewDevice\": \"Speakers (Headset)\\u0000k(R) Audio)\\u0000)\"}");

        Assert.Equal("Speakers (Headset)", new JsonMachineSettingsStore(path).Load().PreviewDevice);
    }
}

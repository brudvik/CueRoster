using System.Text;
using CueRoster.Application.Display;
using CueRoster.Infrastructure.Network;

namespace CueRoster.Infrastructure.Tests;

/// <summary>The packets that share hall screens on the local network.</summary>
public sealed class LiveStatusTests
{
    private static readonly HallDisplay Display = new(
        Guid.NewGuid(), "Vårstevnet", "Hall A", "Sone 1",
        new HallDisplayLine("Fjordbyen Drill", "Åpning · Junior", false, new TimeOnly(10, 4)),
        [new HallDisplayLine("Lunsj", null, true, null)],
        TimeSpan.FromMinutes(3), "PC-1");

    [Fact]
    public void A_packet_reads_back_as_written()
    {
        var sender = Guid.NewGuid();

        var message = LiveStatusMessage.Read(LiveStatusMessage.Write(sender, Display));

        Assert.NotNull(message);
        Assert.Equal(sender, message.Sender);
        Assert.Equal(Display.Now, message.Display.Now);
        Assert.Equal(Display.Upcoming, message.Display.Upcoming);
        Assert.Equal(Display.Delay, message.Display.Delay);
    }

    [Fact]
    public void The_position_travels_with_the_display_and_nonsense_is_dropped()
    {
        var position = new ShowPosition(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 83_000, true, Guid.NewGuid(), 1);

        var read = LiveStatusMessage.Read(LiveStatusMessage.Write(Guid.NewGuid(), Display with { Position = position }))!;
        var bad = LiveStatusMessage.Read(LiveStatusMessage.Write(Guid.NewGuid(), Display with { Position = position with { ElapsedMs = -5 } }))!;

        Assert.Equal(position, read.Display.Position);
        Assert.Null(bad.Display.Position);
        Assert.Equal("Fjordbyen Drill", bad.Display.Now!.Title);
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"App\":\"Other\",\"Version\":1,\"Sender\":\"00000000-0000-0000-0000-000000000001\",\"Display\":null}")]
    [InlineData("{\"App\":\"CueRoster\",\"Version\":2}")]
    [InlineData("{\"App\":\"CueRoster\",\"Version\":1,\"Sender\":\"00000000-0000-0000-0000-000000000001\",\"Display\":{\"Upcoming\":[null]}}")]
    public void Anything_else_on_the_port_is_ignored(string text) =>
        Assert.Null(LiveStatusMessage.Read(Encoding.UTF8.GetBytes(text)));

    [Fact]
    public void Oversized_packets_are_ignored_and_long_or_odd_text_is_cut()
    {
        Assert.Null(LiveStatusMessage.Read(new byte[LiveStatusMessage.MaxBytes + 1]));

        var noisy = Display with
        {
            HallName = "Hall\nA" + new string('x', 500),
            Upcoming = [.. Enumerable.Repeat(Display.Upcoming[0], 10)],
        };
        var bytes = Encoding.UTF8.GetBytes(System.Text.Json.JsonSerializer.Serialize(
            new { App = "CueRoster", Version = 1, Sender = Guid.NewGuid(), Display = noisy }));

        var read = LiveStatusMessage.Read(bytes)!.Display;

        Assert.StartsWith("HallA", read.HallName, StringComparison.Ordinal);
        Assert.Equal(LiveStatusMessage.MaxText, read.HallName.Length);
    }
}

using System.Text.Json;
using CueRoster.Application.Display;

namespace CueRoster.Infrastructure.Network;

/// <summary>
/// The packet a computer sends to share its hall screen: JSON with a marker,
/// a version and a sender identity around the <see cref="HallDisplay"/>.
/// </summary>
/// <param name="App">Always <see cref="Marker"/>; anything else is not ours.</param>
/// <param name="Version">The packet format, <see cref="CurrentVersion"/>.</param>
/// <param name="Sender">Identifies the running CueRoster that sent it.</param>
/// <param name="Display">What its hall screen shows.</param>
internal sealed record LiveStatusMessage(string App, int Version, Guid Sender, HallDisplay Display)
{
    /// <summary>The value of <see cref="App"/>.</summary>
    public const string Marker = "CueRoster";

    /// <summary>The packet format written by this version.</summary>
    public const int CurrentVersion = 1;

    /// <summary>The largest packet sent or accepted; a hall screen is far smaller.</summary>
    public const int MaxBytes = 8 * 1024;

    /// <summary>The longest text kept from a received packet.</summary>
    public const int MaxText = 200;

    /// <summary>The most lines kept from a received packet.</summary>
    public const int MaxLines = 20;

    // A position outside these is not a real one: dropped, the display kept.
    private const long MaxElapsedMs = 24L * 60 * 60 * 1000;
    private const int MaxTrack = 1000;

    private static readonly JsonSerializerOptions Options = new() { MaxDepth = 8 };

    /// <summary>Writes the packet for <paramref name="display"/>.</summary>
    /// <param name="sender">This computer's sender identity.</param>
    /// <param name="display">What to share.</param>
    /// <returns>The bytes, or <see langword="null"/> when they would be too large to send.</returns>
    public static byte[]? Write(Guid sender, HallDisplay display)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(new LiveStatusMessage(Marker, CurrentVersion, sender, Clean(display)), Options);
        return bytes.Length <= MaxBytes ? bytes : null;
    }

    /// <summary>
    /// Reads a received packet. Anyone on the network can send one, so
    /// anything that is not a well-formed CueRoster packet is dropped, and
    /// texts and lists are cut to a size a screen can show.
    /// </summary>
    /// <param name="bytes">The packet.</param>
    /// <returns>The message, or <see langword="null"/> when it is not valid.</returns>
    public static LiveStatusMessage? Read(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is 0 or > MaxBytes)
        {
            return null;
        }

        try
        {
            var message = JsonSerializer.Deserialize<LiveStatusMessage>(bytes, Options);
            return message is { App: Marker, Version: CurrentVersion, Display: { Upcoming: not null } display }
                && display.Upcoming.All(line => line is not null)
                ? message with { Display = Clean(display) }
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static HallDisplay Clean(HallDisplay display) =>
        display with
        {
            EventName = Text(display.EventName),
            HallName = Text(display.HallName),
            ZoneName = Text(display.ZoneName),
            Machine = Text(display.Machine),
            WarmUp = display.WarmUp is null ? null : Text(display.WarmUp),
            Caption = display.Caption is null ? null : Text(display.Caption),
            BreakRemaining = display.BreakRemaining is { } left && left.Duration() <= TimeSpan.FromHours(12) ? left : null,
            Now = display.Now is { } now ? Clean(now) : null,
            Upcoming = [.. display.Upcoming.Take(MaxLines).Select(Clean)],
            Playing = display.Playing is { Number: >= 1 and <= MaxTrack, Count: >= 1 and <= MaxTrack } playing
                ? playing with { Title = Text(playing.Title), Progress = double.IsFinite(playing.Progress) ? Math.Clamp(playing.Progress, 0, 1) : 0 }
                : null,
            Position = display.Position is { ElapsedMs: >= 0 and <= MaxElapsedMs, NextTrack: >= 0 and <= MaxTrack } position ? position : null,
        };

    private static HallDisplayLine Clean(HallDisplayLine line) =>
        line with { Title = Text(line.Title), Detail = line.Detail is null ? null : Text(line.Detail) };

    // Control characters (line breaks included) have no place on a one-line screen.
    private static string Text(string? text) =>
        new string((text ?? string.Empty).Where(c => !char.IsControl(c)).Take(MaxText).ToArray());
}

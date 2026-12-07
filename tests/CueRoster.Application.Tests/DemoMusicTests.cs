using System.Buffers.Binary;
using CueRoster.Application.Music;

namespace CueRoster.Application.Tests;

/// <summary>The music generated for the demo event.</summary>
public sealed class DemoMusicTests
{
    [Fact]
    public void A_piece_is_a_wav_file_of_the_asked_length()
    {
        var wav = DemoMusic.Create(3, TimeSpan.FromSeconds(10));

        Assert.Equal("RIFF"u8.ToArray(), wav[..4]);
        Assert.Equal("WAVE"u8.ToArray(), wav[8..12]);
        var dataBytes = BinaryPrimitives.ReadInt32LittleEndian(wav.AsSpan(40));
        Assert.Equal(10 * DemoMusic.SampleRate * 2, dataBytes);
        Assert.Equal(44 + dataBytes, wav.Length);
    }

    [Fact]
    public void Each_team_gets_its_own_music_and_it_ends_in_silence()
    {
        var first = DemoMusic.Create(1, TimeSpan.FromSeconds(5));
        var second = DemoMusic.Create(2, TimeSpan.FromSeconds(5));

        Assert.NotEqual(first, second);
        Assert.Equal(0, BinaryPrimitives.ReadInt16LittleEndian(first.AsSpan(first.Length - 2)));
        Assert.Contains(Enumerable.Range(0, (first.Length - 44) / 2), i => BinaryPrimitives.ReadInt16LittleEndian(first.AsSpan(44 + (i * 2))) > 8000);
    }
}

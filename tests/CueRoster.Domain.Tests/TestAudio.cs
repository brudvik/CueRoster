using CueRoster.Domain.Music;

namespace CueRoster.Domain.Tests;

/// <summary>Builds audio assets for tests.</summary>
internal static class TestAudio
{
    private static int _counter;

    /// <summary>Creates an asset with a unique hash and the given length in seconds.</summary>
    public static AudioAsset Asset(double seconds, string fileName = "music.mp3")
    {
        var hash = Interlocked.Increment(ref _counter).ToString("x64", System.Globalization.CultureInfo.InvariantCulture);
        return new AudioAsset(hash, fileName, TimeSpan.FromSeconds(seconds));
    }
}

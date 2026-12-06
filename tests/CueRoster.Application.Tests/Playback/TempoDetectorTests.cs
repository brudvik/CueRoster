using CueRoster.Application.Playback;

namespace CueRoster.Application.Tests.Playback;

/// <summary>The tempo of music found from its loudness envelope.</summary>
public sealed class TempoDetectorTests
{
    /// <summary>A drum hit every beat on a quiet bed, 100 slices a second.</summary>
    private static float[] Clicks(double bpm, double firstBeat, double seconds)
    {
        var envelope = Enumerable.Repeat(0.05f, (int)(seconds * 100)).ToArray();
        for (var t = firstBeat; t < seconds; t += 60 / bpm)
        {
            var at = (int)Math.Round(t * 100);
            for (var i = 0; i < 8 && at + i < envelope.Length; i++)
            {
                envelope[at + i] = 0.9f - (i * 0.1f);   // a hit that dies away
            }
        }

        return envelope;
    }

    [Theory]
    [InlineData(120, 0.25)]
    [InlineData(96, 0.4)]
    [InlineData(138, 0.1)]
    public void Finds_the_tempo_and_the_first_beat(double bpm, double firstBeat)
    {
        var found = TempoDetector.Detect(Clicks(bpm, firstBeat, 30), 100)!;

        Assert.InRange(found.Bpm, bpm - 1, bpm + 1);
        Assert.InRange(found.FirstBeat.TotalSeconds, firstBeat - 0.02, firstBeat + 0.02);
    }

    [Fact]
    public void Silence_has_no_tempo() =>
        Assert.Null(TempoDetector.Detect(new float[3000], 100));
}

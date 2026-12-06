using CueRoster.Application.Messaging;
using CueRoster.Application.Persistence;

namespace CueRoster.Application.Playback;

/// <summary>A tempo found in music: beats per minute, and where the first beat falls.</summary>
/// <param name="Bpm">Beats per minute.</param>
/// <param name="FirstBeat">The first beat, from the start of the part examined.</param>
public sealed record TempoEstimate(double Bpm, TimeSpan FirstBeat);

/// <summary>
/// Finds the tempo of music from its loudness envelope: where the music gets
/// louder (an onset, such as a drum hit), and the beat length at which onsets
/// repeat best. Tempos near 120 are preferred a little, since a beat at half
/// or double speed repeats almost as well (marching music sits around there).
/// </summary>
public static class TempoDetector
{
    private const double MinBpm = 60, MaxBpm = 200, PreferredBpm = 120;

    /// <summary>Finds the tempo.</summary>
    /// <param name="envelope">The loudest sample of each equal slice of the music.</param>
    /// <param name="slicesPerSecond">How many slices make a second (100 or more works well).</param>
    /// <returns>The tempo, or <see langword="null"/> when no beat stands out (silence, speech, a free rhythm).</returns>
    public static TempoEstimate? Detect(IReadOnlyList<float> envelope, double slicesPerSecond)
    {
        ArgumentNullException.ThrowIfNull(envelope);
        var minLag = (int)Math.Floor(slicesPerSecond * 60 / MaxBpm);
        var maxLag = (int)Math.Ceiling(slicesPerSecond * 60 / MinBpm);
        if (slicesPerSecond <= 0 || envelope.Count < maxLag * 4 || minLag < 2)
        {
            return null;
        }

        // Onsets: how much louder each slice is than the one before (getting quieter is no beat).
        var raw = new double[envelope.Count];
        for (var i = 1; i < envelope.Count; i++)
        {
            raw[i] = Math.Max(0, Math.Sqrt(Math.Max(0, envelope[i])) - Math.Sqrt(Math.Max(0, envelope[i - 1])));
        }

        // Smoothed over a few slices: a beat between two slices (43.5 slices apart) then still lines up.
        var onsets = Smooth(raw, Math.Max(1, (int)(slicesPerSecond / 50)));

        var mean = onsets.Average();
        if (mean <= 1e-6)
        {
            return null;
        }

        // How well the onsets repeat at each beat length. A beat that is right also repeats at twice its
        // length, so that counts half as well; then the tempo is weighted towards 120 bpm.
        var repeats = new double[(2 * maxLag) + 3];
        for (var lag = minLag; lag < repeats.Length && lag < onsets.Length; lag++)
        {
            var sum = 0.0;
            for (var i = 0; i + lag < onsets.Length; i++)
            {
                sum += (onsets[i] - mean) * (onsets[i + lag] - mean);
            }

            repeats[lag] = sum / (onsets.Length - lag);
        }

        var scores = new double[maxLag + 2];
        for (var lag = minLag; lag <= maxLag + 1; lag++)
        {
            var octaves = Math.Log2(slicesPerSecond * 60 / lag / PreferredBpm);
            scores[lag] = (repeats[lag] + (0.5 * repeats[2 * lag])) * Math.Exp(-0.5 * octaves * octaves / 0.8);
        }

        var best = Enumerable.Range(minLag, maxLag - minLag + 1).MaxBy(lag => scores[lag]);
        if (scores[best] <= 0)
        {
            return null;
        }

        // A parabola through the best score and its neighbours gives the beat length between slices.
        var (left, right) = (scores[Math.Max(minLag, best - 1)], scores[best + 1]);
        var bend = left - (2 * scores[best]) + right;
        var lagExact = best + (bend < 0 ? 0.5 * (left - right) / bend : 0);
        var bpm = slicesPerSecond * 60 / lagExact;
        return new TempoEstimate(Math.Round(bpm, 1), TimeSpan.FromSeconds(Phase(onsets, lagExact) / slicesPerSecond));
    }

    /// <summary>A moving average over <paramref name="radius"/> slices either side.</summary>
    private static double[] Smooth(double[] values, int radius)
    {
        var smooth = new double[values.Length];
        for (var i = 0; i < values.Length; i++)
        {
            var (from, to) = (Math.Max(0, i - radius), Math.Min(values.Length - 1, i + radius));
            var sum = 0.0;
            for (var j = from; j <= to; j++)
            {
                sum += values[j];
            }

            smooth[i] = sum / (to - from + 1);
        }

        return smooth;
    }

    /// <summary>Where in the first beat the onsets line up best, in slices.</summary>
    private static double Phase(double[] onsets, double lag)
    {
        var bestPhase = 0;
        var bestSum = double.MinValue;
        for (var phase = 0; phase < (int)lag; phase++)
        {
            var sum = 0.0;
            for (var at = (double)phase; at < onsets.Length; at += lag)
            {
                sum += onsets[(int)Math.Round(at) is var i && i < onsets.Length ? i : onsets.Length - 1];
            }

            if (sum > bestSum)
            {
                (bestSum, bestPhase) = (sum, phase);
            }
        }

        return bestPhase;
    }
}

/// <summary>Finds the tempo of a part of a music file, for the beat grid in the Sequence window.</summary>
/// <param name="ContentHash">The file.</param>
/// <param name="FileLength">The file's length.</param>
/// <param name="From">Where the part starts in the file.</param>
/// <param name="To">Where it ends.</param>
public sealed record DetectTempo(string ContentHash, TimeSpan FileLength, TimeSpan From, TimeSpan To) : IQuery<TempoEstimate?>;

/// <summary>Handles <see cref="DetectTempo"/>; the file is decoded on a worker thread.</summary>
/// <param name="media">Finds the file.</param>
/// <param name="reader">Decodes it into an envelope.</param>
public sealed class DetectTempoHandler(IMediaStore media, IWaveformReader reader) : IQueryHandler<DetectTempo, TempoEstimate?>
{
    // A slice every 10 ms (up to the reader's limit): fine enough for a beat to within a few milliseconds.
    private const int SlicesPerSecond = 100, MaxSlices = 100_000;

    /// <inheritdoc />
    public Task<TempoEstimate?> HandleAsync(DetectTempo query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (media.FindPath(query.ContentHash) is not { } path || query.FileLength <= TimeSpan.Zero)
        {
            return Task.FromResult<TempoEstimate?>(null);
        }

        return Task.Run(() =>
        {
            var slices = (int)Math.Clamp(query.FileLength.TotalSeconds * SlicesPerSecond, 1, MaxSlices);
            if (reader.Read(path, slices) is not { } envelope)
            {
                return null;
            }

            var rate = slices / query.FileLength.TotalSeconds;
            var from = (int)Math.Clamp(query.From.TotalSeconds * rate, 0, slices);
            var to = (int)Math.Clamp(query.To.TotalSeconds * rate, from, slices);
            return TempoDetector.Detect(envelope[from..to], rate) is { } found
                ? found with { FirstBeat = query.From + found.FirstBeat }
                : null;
        }, cancellationToken);
    }
}

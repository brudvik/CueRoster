using CueRoster.Application.Queries;
using CueRoster.Domain;
using CueRoster.Domain.Teams;

namespace CueRoster.Desktop.ViewModels;

/// <summary>What a piece of the sequence timeline is.</summary>
public enum TimelineKind
{
    /// <summary>The wait between GO and the first track.</summary>
    Wait,

    /// <summary>A track's music.</summary>
    Track,

    /// <summary>A pause between two tracks.</summary>
    Pause,

    /// <summary>Two tracks overlapping in a crossfade.</summary>
    Crossfade,

    /// <summary>The fade at the end of the last track.</summary>
    FadeOut,

    /// <summary>A stop: the sequence waits for GO here (no length on the timeline).</summary>
    Hold,
}

/// <summary>A piece of the timeline, in seconds from GO.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="From">Where it starts.</param>
/// <param name="To">Where it ends.</param>
/// <param name="TrackIndex">The track (for tracks and fades), or the track a transition leads into.</param>
/// <param name="Label">The track's title, or a length such as "5 s".</param>
/// <param name="Peaks">The track file's waveform, if loaded.</param>
/// <param name="FileFrom">Where the track starts in its file, 0–1.</param>
/// <param name="FileTo">Where the track ends in its file, 0–1.</param>
public sealed record TimelineSegment(
    TimelineKind Kind, double From, double To, int TrackIndex, string Label, float[]? Peaks = null, double FileFrom = 0, double FileTo = 1);

/// <summary>A cue point on the timeline.</summary>
/// <param name="Id">The cue point.</param>
/// <param name="At">Seconds from GO.</param>
/// <param name="Name">Its name.</param>
/// <param name="IsSelected">Whether it is the one selected in the list.</param>
public sealed record TimelineCue(Guid Id, double At, string Name, bool IsSelected);

/// <summary>
/// The sequence of an entry laid out in time from GO: the wait, the tracks
/// (crossfading tracks overlap), the pauses, the end fade and the cue points.
/// </summary>
/// <param name="Segments">The pieces, in time order.</param>
/// <param name="Cues">The cue points.</param>
/// <param name="Length">The time from GO to the end of the last track, in seconds.</param>
public sealed record SequenceLayout(IReadOnlyList<TimelineSegment> Segments, IReadOnlyList<TimelineCue> Cues, double Length)
{
    /// <summary>An empty timeline.</summary>
    public static SequenceLayout Empty { get; } = new([], [], 0);

    /// <summary>Gets the beats of tracks with a tempo, in seconds from GO, in time order.</summary>
    public IReadOnlyList<double> Beats { get; init; } = [];

    /// <summary>Lays out <paramref name="entry"/>'s tracks with <paramref name="sequence"/>.</summary>
    /// <param name="entry">The entry and its tracks.</param>
    /// <param name="sequence">The sequence (a straight one when the entry has none).</param>
    /// <param name="peaks">Waveforms by file hash, as far as loaded.</param>
    /// <param name="selectedCue">The cue point selected in the list, if any.</param>
    /// <returns>The layout.</returns>
    public static SequenceLayout Build(EntryView entry, EntrySequence sequence, IReadOnlyDictionary<string, float[]> peaks, Guid? selectedCue)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(sequence);
        ArgumentNullException.ThrowIfNull(peaks);
        var segments = new List<TimelineSegment>();
        var cues = new List<TimelineCue>();
        var beats = new List<double>();
        var time = sequence.StartDelay.TotalSeconds;
        if (time > 0)
        {
            segments.Add(new TimelineSegment(TimelineKind.Wait, 0, time, 0, Seconds(time)));
        }

        for (var i = 0; i < entry.Tracks.Count; i++)
        {
            var track = entry.Tracks[i];
            if (i > 0)
            {
                var transition = sequence.TransitionInto(track.Track);
                var length = transition.Duration.TotalSeconds;
                if (transition.Hold)
                {
                    segments.Add(new TimelineSegment(TimelineKind.Hold, time, time, i, "GO"));
                }
                else if (transition.Crossfade)
                {
                    time -= length;
                    segments.Add(new TimelineSegment(TimelineKind.Crossfade, time, time + length, i, Seconds(length)));
                }
                else if (length > 0)
                {
                    segments.Add(new TimelineSegment(TimelineKind.Pause, time, time + length, i, Seconds(length)));
                    time += length;
                }
            }

            var file = Math.Max(0.001, track.FileLength.TotalSeconds);
            var start = time;
            time += track.Duration.TotalSeconds;
            segments.Add(new TimelineSegment(TimelineKind.Track, start, time, i, track.Title, peaks.GetValueOrDefault(track.ContentHash),
                track.Start.TotalSeconds / file, (track.Start + track.Duration).TotalSeconds / file));
            cues.AddRange(sequence.CuePointsOf(track.Track)
                .Where(c => c.At >= track.Start && c.At <= track.Start + track.Duration)
                .Select(c => new TimelineCue(c.Id, start + (c.At - track.Start).TotalSeconds, c.Name, c.Id == selectedCue)));
            if (sequence.BeatsOf(track.Track) is { } grid)
            {
                beats.AddRange(BeatsIn(grid, track.Start, track.Start + track.Duration).Select(b => start + (b - track.Start).TotalSeconds));
            }
        }

        if (sequence.FadeOut is { } fade && entry.Tracks.Count > 0)
        {
            segments.Add(new TimelineSegment(TimelineKind.FadeOut, Math.Max(0, time - fade.TotalSeconds), time, entry.Tracks.Count - 1, Seconds(fade.TotalSeconds)));
        }

        return new SequenceLayout(segments, cues, time) { Beats = [.. beats.Order()] };
    }

    /// <summary>The beat nearest to <paramref name="seconds"/>, when one is within <paramref name="reach"/>; otherwise the time itself.</summary>
    /// <param name="seconds">A time from GO.</param>
    /// <param name="reach">How far a beat may be, in seconds.</param>
    /// <returns>The time to use.</returns>
    public double Snap(double seconds, double reach = 1)
    {
        var nearest = Beats.Count == 0 ? seconds : Beats.MinBy(b => Math.Abs(b - seconds));
        return Math.Abs(nearest - seconds) <= reach ? nearest : seconds;
    }

    /// <summary>The beats of a grid between two positions in the file (at most one every 0.2 s, so at most a few thousand).</summary>
    private static IEnumerable<TimeSpan> BeatsIn(BeatGrid grid, TimeSpan from, TimeSpan to)
    {
        var first = grid.Nearest(from) < from ? grid.Nearest(from) + grid.Interval : grid.Nearest(from);
        for (var beat = first; beat <= to; beat += grid.Interval)
        {
            yield return beat;
        }
    }

    /// <summary>
    /// Finds the track that plays at <paramref name="seconds"/> from GO, and
    /// where in its file; in a crossfade, the track that comes in.
    /// </summary>
    /// <param name="seconds">The time from GO.</param>
    /// <returns>The track's index and the file position, or <see langword="null"/> in a wait or pause.</returns>
    public (int TrackIndex, double FileFraction)? Locate(double seconds) =>
        Segments.LastOrDefault(s => s.Kind == TimelineKind.Track && seconds >= s.From && seconds <= s.To) is { } track
            ? (track.TrackIndex, track.FileFrom + ((track.FileTo - track.FileFrom) * (seconds - track.From) / Math.Max(0.001, track.To - track.From)))
            : null;

    /// <summary>Gets where track <paramref name="index"/> starts, in seconds from GO.</summary>
    /// <param name="index">The track.</param>
    /// <returns>The time, or zero when the track is not laid out.</returns>
    public double TrackStart(int index) =>
        Segments.FirstOrDefault(s => s.Kind == TimelineKind.Track && s.TrackIndex == index)?.From ?? 0;

    private static string Seconds(double seconds) => $"{seconds:0.#} s";
}

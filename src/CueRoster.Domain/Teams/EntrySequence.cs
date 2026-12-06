namespace CueRoster.Domain.Teams;

/// <summary>
/// How an entry's tracks run on their own once the operator has pressed GO:
/// a wait before the first track, the transition into each following track
/// (a pause or a crossfade), a fade at the end of the last one, and named
/// cue points that send signals (for example to a lighting desk). Set up
/// before the event, so the operator only starts the team.
/// </summary>
/// <param name="StartDelay">The wait between GO and the first track, so the team can take position.</param>
/// <param name="Transitions">The transition into each track after the first; a track without one follows straight on.</param>
/// <param name="FadeOut">How long the last track fades out before its end point, or <see langword="null"/> for none.</param>
/// <param name="CuePoints">Named moments in the tracks, in no particular order.</param>
public sealed record EntrySequence(
    TimeSpan StartDelay,
    IReadOnlyList<TrackTransition> Transitions,
    TimeSpan? FadeOut,
    IReadOnlyList<CuePoint> CuePoints)
{
    /// <summary>The longest wait before the first track or between two tracks.</summary>
    public static readonly TimeSpan MaxWait = TimeSpan.FromMinutes(10);

    /// <summary>The longest crossfade between two tracks.</summary>
    public static readonly TimeSpan MaxCrossfade = TimeSpan.FromSeconds(30);

    /// <summary>The longest fade at the end of the last track.</summary>
    public static readonly TimeSpan MaxFadeOut = TimeSpan.FromSeconds(60);

    /// <summary>The longest fade at the start of the first track.</summary>
    public static readonly TimeSpan MaxFadeIn = TimeSpan.FromSeconds(30);

    /// <summary>The most cue points an entry can have.</summary>
    public const int MaxCuePoints = 200;

    /// <summary>Gets how long the first track fades in from silence, or <see langword="null"/> for none.</summary>
    public TimeSpan? FadeIn { get; init; }

    /// <summary>Gets the shape of every fade of the sequence: the fade in, crossfades and the end fade.</summary>
    public FadeCurve Curve { get; init; }

    /// <summary>Gets the tempo and first beat of tracks that have one, for snapping cue points to the beat.</summary>
    public IReadOnlyList<BeatGrid> Beats { get; init; } = [];

    /// <summary>A sequence that plays the tracks straight after each other, with no wait, fade or cue points.</summary>
    public static EntrySequence Straight { get; } = new(TimeSpan.Zero, [], null, []);

    /// <summary>Gets the transition into <paramref name="track"/>; a straight follow-on when none is set.</summary>
    /// <param name="track">A track after the first.</param>
    /// <returns>The transition.</returns>
    public TrackTransition TransitionInto(TrackId track) =>
        Transitions.FirstOrDefault(t => t.Track == track) ?? new TrackTransition(track, TimeSpan.Zero, false);

    /// <summary>Gets the cue points of <paramref name="track"/>, in time order.</summary>
    /// <param name="track">The track.</param>
    /// <returns>The cue points.</returns>
    public IEnumerable<CuePoint> CuePointsOf(TrackId track) => CuePoints.Where(c => c.Track == track).OrderBy(c => c.At);

    /// <summary>Gets the beat grid of <paramref name="track"/>, if it has one.</summary>
    /// <param name="track">The track.</param>
    /// <returns>The grid, or <see langword="null"/>.</returns>
    public BeatGrid? BeatsOf(TrackId track) => Beats.FirstOrDefault(b => b.Track == track);

    /// <summary>
    /// Checks the sequence against <paramref name="entry"/>'s tracks and
    /// returns it with names tidied.
    /// </summary>
    /// <exception cref="DomainException">A time is out of range, or a transition or cue point refers to a track the entry does not have.</exception>
    internal EntrySequence Validated(Entry entry)
    {
        Within(StartDelay, MaxWait, "The wait before the first track");
        if (FadeOut is { } fade && (fade <= TimeSpan.Zero || fade > MaxFadeOut))
        {
            throw new DomainException(DomainErrorCode.InvalidDuration, "The fade at the end must be more than zero and at most 60 seconds.");
        }

        if (FadeIn is { } fadeIn && (fadeIn <= TimeSpan.Zero || fadeIn > MaxFadeIn))
        {
            throw new DomainException(DomainErrorCode.InvalidDuration, "The fade at the start must be more than zero and at most 30 seconds.");
        }

        var beats = ValidatedBeats(entry);
        var transitions = (Transitions ?? throw new DomainException("The transitions are missing.")).ToList();
        foreach (var transition in transitions)
        {
            var index = entry.Tracks.ToList().FindIndex(t => t.Id == transition.Track);
            if (index < 1)
            {
                throw new DomainException(DomainErrorCode.NotFound, $"Track {transition.Track} is not a track after the first of the entry.");
            }

            if (transition.Hold && transition.Crossfade)
            {
                throw new DomainException(DomainErrorCode.InvalidDuration, "A stop cannot also be a crossfade.");
            }

            Within(transition.Duration, transition.Crossfade ? MaxCrossfade : MaxWait, "A transition");
            if (transition.Crossfade && transition.Duration <= TimeSpan.Zero)
            {
                throw new DomainException(DomainErrorCode.InvalidDuration, "A crossfade must last more than zero.");
            }
        }

        if (transitions.Select(t => t.Track).Distinct().Count() != transitions.Count)
        {
            throw new DomainException(DomainErrorCode.InvalidDuration, "A track has more than one transition.");
        }

        var cuePoints = (CuePoints ?? throw new DomainException("The cue points are missing.")).ToList();
        if (cuePoints.Count > MaxCuePoints || cuePoints.Select(c => c.Id).Distinct().Count() != cuePoints.Count)
        {
            throw new DomainException(DomainErrorCode.InvalidDuration, "Too many cue points, or two with the same identity.");
        }

        var tidied = cuePoints.Select(c =>
        {
            var track = entry.FindTrack(c.Track) ?? throw Guard.NotFound("Track", c.Track);
            if (c.At < TimeSpan.Zero || c.At > track.Asset.Duration)
            {
                throw new DomainException(DomainErrorCode.InvalidDuration, "A cue point is outside its track.");
            }

            // Control characters mean nothing in a cue number or note, and could cut a message short on the wire.
            var value = c.Value is null ? null : string.Concat(c.Value.Where(ch => !char.IsControl(ch))).Trim();
            if (value is { Length: > CuePoint.MaxValueLength })
            {
                throw new DomainException(DomainErrorCode.InvalidDuration, $"A cue point's value is longer than {CuePoint.MaxValueLength} characters.");
            }

            return c with { Name = Guard.Name(c.Name, "Cue point"), Value = string.IsNullOrEmpty(value) ? null : value };
        }).ToList();
        // A stop waits for GO however long it takes: a pause given with it means nothing.
        transitions = [.. transitions.Select(t => t.Hold ? t with { Duration = TimeSpan.Zero } : t)];
        return this with { Transitions = transitions, CuePoints = tidied, Beats = beats };
    }

    private List<BeatGrid> ValidatedBeats(Entry entry)
    {
        var beats = (Beats ?? []).ToList();
        foreach (var grid in beats)
        {
            var track = entry.FindTrack(grid.Track) ?? throw Guard.NotFound("Track", grid.Track);
            if (!(grid.Bpm >= BeatGrid.MinBpm && grid.Bpm <= BeatGrid.MaxBpm) || grid.FirstBeat < TimeSpan.Zero || grid.FirstBeat > track.Asset.Duration)
            {
                throw new DomainException(DomainErrorCode.InvalidDuration, "A tempo must be 40–250 BPM, with its first beat inside the track.");
            }
        }

        if (beats.Select(b => b.Track).Distinct().Count() != beats.Count)
        {
            throw new DomainException(DomainErrorCode.InvalidDuration, "A track has more than one tempo.");
        }

        return beats;
    }

    private static void Within(TimeSpan value, TimeSpan max, string what)
    {
        if (value < TimeSpan.Zero || value > max)
        {
            throw new DomainException(DomainErrorCode.InvalidDuration, $"{what} must be between zero and {max}.");
        }
    }
}

namespace CueRoster.Domain.Teams;

/// <summary>The transition into a track from the one before it.</summary>
/// <param name="Track">The track the transition leads into.</param>
/// <param name="Duration">The pause between the two tracks, or how long they overlap in a crossfade.</param>
/// <param name="Crossfade">Whether the tracks overlap, the first fading out while the next starts.</param>
/// <param name="Hold">
/// Whether the sequence stops after the track before and waits for the
/// operator's GO, for a speech, a prize or a part without music.
/// </param>
public sealed record TrackTransition(TrackId Track, TimeSpan Duration, bool Crossfade, bool Hold = false);

/// <summary>A named moment in a track that sends a signal when it is played, such as "Lights to blue".</summary>
/// <param name="Id">The cue point's identity.</param>
/// <param name="Track">The track it belongs to.</param>
/// <param name="At">The position in the music file (not affected by trimming).</param>
/// <param name="Name">What happens, as the signal names it.</param>
/// <param name="Kind">What kind of equipment it is for, so each output can take its own.</param>
/// <param name="Value">
/// What the equipment should do, if it needs more than the name: a cue
/// number on a lighting desk ("12.5"), a MIDI note, or the text a hall screen
/// shows.
/// </param>
public sealed record CuePoint(Guid Id, TrackId Track, TimeSpan At, string Name, CueKind Kind = CueKind.General, string? Value = null)
{
    /// <summary>The longest value a cue point can carry.</summary>
    public const int MaxValueLength = 120;
}

/// <summary>What kind of equipment a cue point is for.</summary>
public enum CueKind
{
    /// <summary>Anything: every output receives it.</summary>
    General,

    /// <summary>Lights, such as a desk's cue.</summary>
    Light,

    /// <summary>Sound, such as a mixer's scene.</summary>
    Sound,

    /// <summary>Effects such as smoke, confetti or pyro.</summary>
    Effect,

    /// <summary>Video or projection.</summary>
    Video,

    /// <summary>A text the hall screen shows for a few seconds (the value, or else the name).</summary>
    Text,
}

/// <summary>The shape of a fade.</summary>
public enum FadeCurve
{
    /// <summary>The volume changes evenly: simple, but a crossfade dips in the middle.</summary>
    Linear,

    /// <summary>
    /// Equal power: the two tracks of a crossfade together keep the same
    /// loudness, and a fade out stays full longer before it falls.
    /// </summary>
    EqualPower,
}

/// <summary>The tempo of a track, so cue points can snap to its beats.</summary>
/// <param name="Track">The track.</param>
/// <param name="Bpm">Beats per minute.</param>
/// <param name="FirstBeat">Where the first beat is in the music file.</param>
public sealed record BeatGrid(TrackId Track, double Bpm, TimeSpan FirstBeat)
{
    /// <summary>The slowest tempo accepted.</summary>
    public const double MinBpm = 40;

    /// <summary>The fastest tempo accepted.</summary>
    public const double MaxBpm = 250;

    /// <summary>Gets the time between two beats.</summary>
    public TimeSpan Interval => TimeSpan.FromMinutes(1 / Bpm);

    /// <summary>Gets the beat nearest to a position in the music file.</summary>
    /// <param name="at">A position in the music file.</param>
    /// <returns>The nearest beat (never before the first).</returns>
    public TimeSpan Nearest(TimeSpan at)
    {
        var beats = Math.Max(0, Math.Round((at - FirstBeat) / Interval));
        return FirstBeat + (Interval * beats);
    }
}

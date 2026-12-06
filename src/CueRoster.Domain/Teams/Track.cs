using CueRoster.Domain.Music;

namespace CueRoster.Domain.Teams;

/// <summary>
/// One piece of music in an <see cref="Entry"/>, optionally trimmed so playback
/// starts later or stops earlier than the file itself.
/// </summary>
public sealed class Track
{
    /// <summary>Creates a track that plays the whole file. Only the event adds tracks.</summary>
    internal Track(TrackId id, string title, AudioAsset asset)
    {
        Id = id;
        Title = title;
        Asset = asset;
    }

    /// <summary>Gets the identifier.</summary>
    public TrackId Id { get; }

    /// <summary>Gets the title, for example "Entrance" or "Routine".</summary>
    public string Title { get; internal set; }

    /// <summary>Gets the music file.</summary>
    public AudioAsset Asset { get; private set; }

    /// <summary>Records the music's measured loudness (the file itself is unchanged).</summary>
    /// <param name="loudness">The measurement.</param>
    internal void SetLoudness(Loudness loudness) => Asset = Asset with { Loudness = loudness };

    /// <summary>Gets where playback starts within the file; zero plays from the beginning.</summary>
    public TimeSpan Start { get; private set; }

    /// <summary>Gets where playback stops within the file, or <see langword="null"/> to play to the end.</summary>
    public TimeSpan? End { get; private set; }

    /// <summary>Gets the time this track actually plays, after trimming.</summary>
    public TimeSpan EffectiveDuration => (End ?? Asset.Duration) - Start;

    /// <summary>Sets the start and end points.</summary>
    /// <param name="start">Where to start; zero or later, before the end.</param>
    /// <param name="end">Where to stop, or <see langword="null"/> for the end of the file.</param>
    /// <exception cref="DomainException">The points are outside the file or in the wrong order.</exception>
    internal void Trim(TimeSpan start, TimeSpan? end)
    {
        var stop = end ?? Asset.Duration;
        if (start < TimeSpan.Zero || stop > Asset.Duration || start >= stop)
        {
            throw new DomainException(
                DomainErrorCode.InvalidTrim,
                $"Trim {start}–{stop} is outside the file (0–{Asset.Duration}) or start is not before end.");
        }

        Start = start;
        End = end;
    }
}

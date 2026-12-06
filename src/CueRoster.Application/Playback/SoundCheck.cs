using CueRoster.Application.Queries;
using CueRoster.Domain;

namespace CueRoster.Application.Playback;

/// <summary>One track in a sound check: the first seconds of it, as it will play.</summary>
/// <param name="Number">The program line's number.</param>
/// <param name="Entry">The entry.</param>
/// <param name="Track">The track.</param>
/// <param name="Team">The team's name.</param>
/// <param name="EntryTitle">The entry, such as "Senior troop".</param>
/// <param name="TrackTitle">The track, such as "Entrance".</param>
/// <param name="From">Where to start: the track's start point.</param>
/// <param name="To">Where to stop: a few seconds in, or the track's end when it is shorter.</param>
public sealed record SoundCheckItem(
    int Number, EntryId Entry, TrackId Track, string Team, string EntryTitle, string TrackTitle, TimeSpan From, TimeSpan To)
{
    /// <summary>Gets the entry and the track, such as "Senior troop · Entrance".</summary>
    public string Title => $"{EntryTitle} · {TrackTitle}";
}

/// <summary>
/// The sound check before an event: the opening seconds of every track in a
/// zone's program, in playing order, listened to on the headphones. A wrong
/// file, a silent start or a distorted one is heard in minutes, not during
/// the show.
/// </summary>
public static class SoundCheck
{
    /// <summary>How much of each track is played by default.</summary>
    public static readonly TimeSpan DefaultSnippet = TimeSpan.FromSeconds(10);

    /// <summary>Lists the tracks of <paramref name="runOrder"/> to check; breaks and entries without music are skipped.</summary>
    /// <param name="runOrder">The zone's program.</param>
    /// <param name="snippet">How much of each track to play.</param>
    /// <returns>The tracks, in playing order.</returns>
    public static IReadOnlyList<SoundCheckItem> Build(RunOrderView runOrder, TimeSpan snippet)
    {
        ArgumentNullException.ThrowIfNull(runOrder);
        var items = new List<SoundCheckItem>();
        var number = 0;
        foreach (var line in runOrder.Lines)
        {
            if (line.Entry is not { } entry)
            {
                continue;
            }

            number++;
            foreach (var track in entry.Tracks)
            {
                var length = track.Duration < snippet ? track.Duration : snippet;
                items.Add(new SoundCheckItem(number, entry.Entry, track.Track, entry.TeamName, entry.Title, track.Title,
                    track.Start, track.Start + length));
            }
        }

        return items;
    }
}

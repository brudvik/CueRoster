using CueRoster.Domain;
using CueRoster.Domain.Scheduling;
using CueRoster.Domain.Teams;

namespace CueRoster.Application.Playback;

/// <summary>
/// One step of a zone's program as GO sees it: one track of an entry, or a
/// line without music (a break, or an entry that has no tracks yet).
/// </summary>
/// <remarks>
/// The program is flattened into cues so that GO, back and skip are simple
/// index moves: an entry with three tracks is three cues in a row.
/// </remarks>
/// <param name="Item">The program line the cue belongs to.</param>
/// <param name="TrackIndex">The track's position in the entry; 0 for lines without music.</param>
/// <param name="Entry">The entry, or <see langword="null"/> for a break.</param>
/// <param name="Track">The track to play, or <see langword="null"/> when the line has no music.</param>
/// <param name="BreakLabel">The break's label, for breaks.</param>
internal sealed record Cue(ProgramItemId Item, int TrackIndex, Entry? Entry, Track? Track, string? BreakLabel)
{
    /// <summary>Flattens the program of <paramref name="zoneId"/> into cues, in order.</summary>
    /// <param name="evt">The open event.</param>
    /// <param name="zoneId">The zone whose program is played.</param>
    /// <returns>The cues; empty when the program is empty.</returns>
    public static IReadOnlyList<Cue> Build(CompetitionEvent evt, ZoneId zoneId)
    {
        var cues = new List<Cue>();
        foreach (var item in evt.GetRunOrder(zoneId).Items)
        {
            if (item.Kind == ProgramItemKind.Break)
            {
                cues.Add(new Cue(item.Id, 0, null, null, item.Label));
                continue;
            }

            var entry = evt.GetEntry(item.EntryId!.Value);
            if (entry.Tracks.Count == 0)
            {
                cues.Add(new Cue(item.Id, 0, entry, null, null));
                continue;
            }

            for (var i = 0; i < entry.Tracks.Count; i++)
            {
                cues.Add(new Cue(item.Id, i, entry, entry.Tracks[i], null));
            }
        }

        return cues;
    }
}

/// <summary>
/// Where GO goes next. Kept as a program line and track number rather than a
/// plain index, so it survives volunteers editing the program during the show.
/// </summary>
/// <remarks>
/// Two kinds: a cue the operator chose ("set as next") follows that line
/// wherever it is moved; after GO, the cursor is anchored on the cue that
/// just played and means "whatever comes after it now". So moving a team
/// that is not ready further down does not drag GO along with it, and an
/// entry added after the last one played is reached even at the end.
/// </remarks>
/// <param name="Item">The line of the cue, or <see langword="null"/> before anything is known.</param>
/// <param name="TrackIndex">The track within that line.</param>
/// <param name="Fallback">The cue index last seen, used if the line has been removed.</param>
/// <param name="After">Whether the cursor means the cue after <paramref name="Item"/> (it just played) rather than the cue itself.</param>
internal sealed record CueCursor(ProgramItemId? Item, int TrackIndex, int Fallback, bool After = false)
{
    /// <summary>The start of the program.</summary>
    public static CueCursor Start { get; } = new(null, 0, 0);

    /// <summary>Points at the cue with index <paramref name="index"/> in <paramref name="cues"/>.</summary>
    public static CueCursor At(IReadOnlyList<Cue> cues, int index) =>
        index >= 0 && index < cues.Count
            ? new CueCursor(cues[index].Item, cues[index].TrackIndex, index)
            : new CueCursor(null, 0, Math.Max(0, index));

    /// <summary>Points after the cue with index <paramref name="index"/>, which has just played.</summary>
    public static CueCursor AfterPlayed(IReadOnlyList<Cue> cues, int index) =>
        new(cues[index].Item, cues[index].TrackIndex, index + 1, After: true);

    /// <summary>Finds the cursor's index in the current cues; may equal the count (end of program).</summary>
    public int Resolve(IReadOnlyList<Cue> cues)
    {
        if (Item is { } item)
        {
            var exact = FindIndex(cues, cue => cue.Item == item && cue.TrackIndex == TrackIndex);
            if (exact >= 0)
            {
                return After ? exact + 1 : exact;
            }

            // The entry lost tracks. Before playing: go to the line's first
            // remaining cue. After playing: later tracks have moved down into
            // the played track's place, so continue from there, or after the line.
            var line = FindIndex(cues, cue => cue.Item == item);
            if (line >= 0 && !After)
            {
                return line;
            }

            if (line >= 0)
            {
                var next = FindIndex(cues, cue => cue.Item == item && cue.TrackIndex >= TrackIndex);
                var end = line;
                while (end < cues.Count && cues[end].Item == item)
                {
                    end++;
                }

                return next >= 0 ? next : end;
            }
        }

        return Math.Min(Fallback, cues.Count);
    }

    private static int FindIndex(IReadOnlyList<Cue> cues, Func<Cue, bool> match)
    {
        for (var i = 0; i < cues.Count; i++)
        {
            if (match(cues[i]))
            {
                return i;
            }
        }

        return -1;
    }
}

using CueRoster.Domain.Teams;

namespace CueRoster.Domain;

// An entry's sequence: its tracks running on their own after GO.
public sealed partial class CompetitionEvent
{
    /// <summary>Sets how an entry's tracks run after GO, or makes each track need its own GO again.</summary>
    /// <param name="entryId">The entry.</param>
    /// <param name="sequence">The sequence, or <see langword="null"/> for none.</param>
    /// <exception cref="DomainException">The entry does not exist, or the sequence does not fit its tracks.</exception>
    public void SetSequence(EntryId entryId, EntrySequence? sequence)
    {
        var entry = GetEntry(entryId);
        entry.Sequence = sequence?.Validated(entry);
    }

    /// <summary>
    /// The sequence as it can be stored: transitions and cue points of tracks
    /// that have since been removed are left out.
    /// </summary>
    private static EntrySequence? Current(Entry entry) =>
        entry.Sequence is not { } sequence ? null : sequence with
        {
            Transitions = [.. sequence.Transitions.Where(t => entry.Tracks.Skip(1).Any(track => track.Id == t.Track))],
            CuePoints = [.. sequence.CuePoints.Where(c => entry.FindTrack(c.Track) is not null)],
        };
}

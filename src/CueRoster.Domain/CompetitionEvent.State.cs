using CueRoster.Domain.Snapshots;

namespace CueRoster.Domain;

// The setup lock and putting back an earlier state (undo).
public sealed partial class CompetitionEvent
{
    /// <summary>
    /// Gets whether the setup (event details, halls, zones, teams, entries and
    /// music) is locked for the show. The program and favorites stay open.
    /// </summary>
    /// <remarks>
    /// The lock guards against accidents by volunteers on the day, not against
    /// bad intent: the file is open, so a password would only pretend to
    /// protect it. Locking and unlocking are logged like any change.
    /// </remarks>
    public bool IsSetupLocked { get; private set; }

    /// <summary>Locks the setup.</summary>
    public void LockSetup() => IsSetupLocked = true;

    /// <summary>Unlocks the setup.</summary>
    public void UnlockSetup() => IsSetupLocked = false;

    /// <summary>
    /// Puts back the content of an earlier snapshot of this event, in place:
    /// name, date, logo and colour, halls, zones, teams, entries, run orders and favorites.
    /// </summary>
    /// <remarks>
    /// The change log and the setup lock are deliberately kept: undo must
    /// never rewrite history, and must never be a way round the lock. The
    /// event object stays the same, so the player keeps playing.
    /// </remarks>
    /// <param name="snapshot">An earlier snapshot of this event.</param>
    /// <exception cref="DomainException">The snapshot belongs to another event or is invalid.</exception>
    public void RestoreState(EventSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.Id != Id.Value)
        {
            throw new DomainException("The snapshot belongs to another event.");
        }

        // Rebuild with every rule checked first, so a bad snapshot changes nothing.
        var restored = FromSnapshot(snapshot with { ChangeLog = [] });

        // Loudness is measured in the background and is not an undoable
        // change: keep every measurement made since the snapshot was taken.
        var measured = Entries.SelectMany(entry => entry.Tracks).Select(track => track.Asset)
            .Concat(_favorites.Select(favorite => favorite.Asset))
            .Where(asset => asset.Loudness is not null)
            .DistinctBy(asset => asset.ContentHash)
            .ToList();
        foreach (var asset in measured)
        {
            restored.ApplyLoudness(asset.ContentHash, asset.Loudness!);
        }

        Name = restored.Name;
        Date = restored.Date;
        Logo = restored.Logo;
        AccentColor = restored.AccentColor;
        Replace(_halls, restored._halls);
        Replace(_teams, restored._teams);
        Replace(_favorites, restored._favorites);
        _runOrders.Clear();
        foreach (var (zone, runOrder) in restored._runOrders)
        {
            _runOrders.Add(zone, runOrder);
        }
    }

    private static void Replace<T>(List<T> target, List<T> source)
    {
        target.Clear();
        target.AddRange(source);
    }
}

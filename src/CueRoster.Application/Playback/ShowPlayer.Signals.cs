using CueRoster.Domain;
using CueRoster.Domain.Teams;

namespace CueRoster.Application.Playback;

// Show signals: collected under the lock, raised after it.
public sealed partial class ShowPlayer
{
    /// <summary>How many signals <see cref="GetRecentSignals"/> keeps.</summary>
    public const int RecentSignalCount = 100;

    private readonly List<ShowSignal> _signals = [];
    private readonly Queue<ShowSignal> _recent = new();

    /// <summary>
    /// Raised for each moment in the show (outside the lock, on the thread that
    /// caused it, which may be the <see cref="PlaybackTicker"/>'s).
    /// </summary>
    public event EventHandler<ShowSignal>? Signal;

    /// <summary>Gets the latest signals, newest last.</summary>
    /// <returns>Up to <see cref="RecentSignalCount"/> signals.</returns>
    public IReadOnlyList<ShowSignal> GetRecentSignals()
    {
        lock (_gate)
        {
            return [.. _recent];
        }
    }

    private void Emit(ShowSignalKind kind, ProgramItemId? item, Entry? entry, Track? track, string? label = null, TimeSpan? duration = null)
    {
        var evt = _session.Current;
        var team = entry is not null && evt is not null ? evt.GetTeam(entry.TeamId).Name : label;
        var signal = new ShowSignal(kind, _clock.GetLocalNow(), evt is null ? null : EffectiveZone(evt)?.Value, item?.Value,
            entry?.Id.Value, track?.Id.Value, team, track?.Title, kind is ShowSignalKind.CuePoint or ShowSignalKind.BreakStarted ? label : null,
            duration);
        _signals.Add(signal);
        _recent.Enqueue(signal);
        while (_recent.Count > RecentSignalCount)
        {
            _recent.Dequeue();
        }
    }

    private void FlushSignals()
    {
        List<ShowSignal> batch;
        lock (_gate)
        {
            if (_signals.Count == 0)
            {
                return;
            }

            batch = [.. _signals];
            _signals.Clear();
        }

        foreach (var signal in batch)
        {
            Signal?.Invoke(this, signal);
        }
    }
}

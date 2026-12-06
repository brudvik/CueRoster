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

    private void Emit(
        ShowSignalKind kind, ProgramItemId? item, Entry? entry, Track? track, string? label = null, TimeSpan? duration = null, CuePoint? point = null)
    {
        var evt = _session.Current;
        var team = entry is not null && evt is not null ? evt.GetTeam(entry.TeamId).Name : label;
        var zone = evt is null ? null : EffectiveZone(evt);
        var signal = new ShowSignal(kind, _clock.GetLocalNow(), zone?.Value, item?.Value,
            entry?.Id.Value, track?.Id.Value, team, track?.Title, kind is ShowSignalKind.CuePoint or ShowSignalKind.BreakStarted ? label : null,
            duration)
        {
            // Several computers may send to the same network: every signal says where it comes from.
            ZoneName = zone is { } z ? evt!.GetZone(z).Name : null,
            Machine = _session.CurrentOperator.Machine,
            CueKind = point?.Kind,
            Value = point?.Value,
            EntryNumber = entry is not null && zone is { } played && item is { } line ? NumberOf(evt!, played, line) : null,
        };
        _signals.Add(signal);
        _recent.Enqueue(signal);
        while (_recent.Count > RecentSignalCount)
        {
            _recent.Dequeue();
        }
    }

    /// <summary>The entry's number in the program (breaks are not counted), from 1.</summary>
    private static int? NumberOf(CompetitionEvent evt, ZoneId zone, ProgramItemId item)
    {
        var number = 0;
        foreach (var line in evt.GetRunOrder(zone).Items)
        {
            number += line.EntryId is null ? 0 : 1;
            if (line.Id == item)
            {
                return number;
            }
        }

        return null;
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

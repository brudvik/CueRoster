using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Domain;

namespace CueRoster.Application.Queries;

/// <summary>
/// Checks the open event for things to fix before the show: entries without
/// music, entries over their maximum time, entries not scheduled, empty zones.
/// </summary>
public sealed record GetValidationIssues : IQuery<IReadOnlyList<ValidationIssue>>;

/// <summary>The kinds of problem the validation finds. The UI translates each kind.</summary>
public enum ValidationIssueKind
{
    /// <summary>An entry has no tracks, so nothing would play.</summary>
    EntryWithoutTracks,

    /// <summary>An entry's tracks together are longer than its maximum time.</summary>
    EntryOverMaxDuration,

    /// <summary>An entry is not in any zone's run order.</summary>
    EntryNotScheduled,

    /// <summary>A zone's run order has no entries.</summary>
    ZoneWithoutEntries,

    /// <summary>A track plays noticeable silence before or after its music; it can be trimmed.</summary>
    TrackWithSilence,
}

/// <summary>One problem found by validation.</summary>
/// <param name="Kind">What kind of problem it is.</param>
/// <param name="Entry">The entry concerned, if any.</param>
/// <param name="Zone">The zone concerned, if any.</param>
/// <param name="Subject">A short name of what is concerned, such as "Nordlys Drill – Squad", for display.</param>
/// <param name="Overrun">How much an entry is over its maximum time, for <see cref="ValidationIssueKind.EntryOverMaxDuration"/>.</param>
/// <param name="Track">The track concerned, for <see cref="ValidationIssueKind.TrackWithSilence"/>.</param>
/// <param name="Silence">The silence at the start and at the end, for <see cref="ValidationIssueKind.TrackWithSilence"/>.</param>
public sealed record ValidationIssue(
    ValidationIssueKind Kind, EntryId? Entry, ZoneId? Zone, string Subject, TimeSpan? Overrun,
    TrackId? Track = null, (TimeSpan Start, TimeSpan End)? Silence = null);

/// <summary>Handles <see cref="GetValidationIssues"/>.</summary>
/// <param name="session">The session holding the open event.</param>
public sealed class GetValidationIssuesHandler(IEventSession session)
    : EventQueryHandler<GetValidationIssues, IReadOnlyList<ValidationIssue>>(session)
{
    /// <inheritdoc />
    protected override IReadOnlyList<ValidationIssue> Read(CompetitionEvent evt, GetValidationIssues query)
    {
        var issues = new List<ValidationIssue>();

        foreach (var team in evt.Teams)
        {
            foreach (var entry in team.Entries)
            {
                var subject = $"{team.Name} – {entry.Title}";
                var zone = evt.FindScheduledZone(entry.Id);

                if (entry.Tracks.Count == 0)
                {
                    issues.Add(new(ValidationIssueKind.EntryWithoutTracks, entry.Id, zone, subject, null));
                }

                if (entry.Overrun is { } overrun)
                {
                    issues.Add(new(ValidationIssueKind.EntryOverMaxDuration, entry.Id, zone, subject, overrun));
                }

                foreach (var track in entry.Tracks.Where(t => t.SuggestSilenceTrim() is not null))
                {
                    issues.Add(new(ValidationIssueKind.TrackWithSilence, entry.Id, zone, $"{subject} · {track.Title}", null,
                        track.Id, (track.SilentStart, track.SilentEnd)));
                }

                if (zone is null)
                {
                    issues.Add(new(ValidationIssueKind.EntryNotScheduled, entry.Id, null, subject, null));
                }
            }
        }

        foreach (var hall in evt.Halls)
        {
            foreach (var zone in hall.Zones.Where(zone => !evt.GetRunOrder(zone.Id).Items.Any(item => item.EntryId is not null)))
            {
                issues.Add(new(ValidationIssueKind.ZoneWithoutEntries, null, zone.Id, $"{hall.Name} – {zone.Name}", null));
            }
        }

        return issues;
    }
}

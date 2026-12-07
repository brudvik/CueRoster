using System.Text.Json.Serialization;
using CueRoster.Application.Auditing;
using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Domain;
using CueRoster.Domain.Auditing;

namespace CueRoster.Application.Persistence;

/// <summary>
/// Brings a returned zone package's change log back into the open event:
/// what was played on that floor and when, so the time report and the log
/// cover every floor. Only the log comes back; the package's other changes
/// (such as a moved entry) are in the log for the organiser to see, but are
/// not copied, so a floor cannot overwrite the organiser's plan.
/// </summary>
/// <param name="Path">The package. Not logged: a path can show the user's name.</param>
public sealed record MergeZonePackage([property: JsonIgnore] string Path) : ICommand<MergeResult>, IEventChange
{
    /// <summary>Gets the package's file name, which the change log shows instead of the path.</summary>
    public string Package => System.IO.Path.GetFileName(Path);
}

/// <summary>What bringing a zone package back did.</summary>
/// <param name="Added">How many log lines were new.</param>
/// <param name="Zone">The package's floor, if it has one.</param>
public sealed record MergeResult(int Added, string? Zone);

/// <summary>Handles <see cref="MergeZonePackage"/>.</summary>
/// <param name="session">The open event.</param>
/// <param name="documents">Reads the package.</param>
public sealed class MergeZonePackageCommandHandler(IEventSession session, IEventDocumentStore documents)
    : ICommandHandler<MergeZonePackage, MergeResult>
{
    // A floor computer writes a few thousand lines on a long day. The limits
    // keep a damaged or forged package from swelling the organiser's
    // document past what can be opened again.
    private const int MaxLines = 50_000;
    private const int MaxDetailsLength = 4_096;
    private const long MaxDetailsTotal = 8_000_000;

    /// <inheritdoc />
    /// <exception cref="DomainException">The package belongs to another event.</exception>
    public async Task<MergeResult> HandleAsync(MergeZonePackage command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        var evt = session.RequireCurrent();

        // ConfigureAwait(true): the event is only touched on the caller's (UI) thread.
        var package = await documents.OpenAsync(command.Path, cancellationToken).ConfigureAwait(true);
        if (package.Id != evt.Id)
        {
            throw new DomainException(DomainErrorCode.OtherEvent, $"{command.Package} belongs to another event.");
        }

        // Only what happened on the package's own floor comes back: a package
        // cannot add lines about other floors (or about the organiser's setup),
        // which the organiser's own log already holds.
        var floor = package.Halls.SelectMany(h => h.Zones).FirstOrDefault();
        var known = evt.Halls.SelectMany(h => h.Zones).Any(z => floor is not null && z.Id == floor.Id);
        var lines = known ? Within(package.ChangeLog.Entries.Where(e => e.Zone == floor!.Id)) : [];
        var added = evt.ChangeLog.Merge(lines);
        return new MergeResult(added, floor?.Name);
    }

    // The floor's lines up to the limits; a line with an oversized text is left out.
    private static List<ChangeLogEntry> Within(IEnumerable<ChangeLogEntry> entries)
    {
        var kept = new List<ChangeLogEntry>();
        long total = 0;
        foreach (var entry in entries)
        {
            if (entry.Details.Length > MaxDetailsLength)
            {
                continue;
            }

            total += entry.Details.Length;
            if (kept.Count == MaxLines || total > MaxDetailsTotal)
            {
                break;
            }

            kept.Add(entry);
        }

        return kept;
    }
}

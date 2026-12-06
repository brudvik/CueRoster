using CueRoster.Application.Auditing;
using CueRoster.Application.Messaging;
using CueRoster.Application.Session;
using CueRoster.Domain;
using CueRoster.Domain.Music;

namespace CueRoster.Application.Import;

/// <summary>One row of a registration list: a team's entry, optionally with its music file.</summary>
/// <param name="Team">The team's name.</param>
/// <param name="Club">The club, if given.</param>
/// <param name="Entry">The entry's title.</param>
/// <param name="Category">The category, if given.</param>
/// <param name="MaxDuration">The maximum time, if given.</param>
/// <param name="MusicFile">The music file's name as written in the list, if given.</param>
/// <param name="Order">The start number or place in the running order, if the list gives one.</param>
/// <param name="Zone">The floor (zone) the entry performs on, by name or number, if the list gives one.</param>
public sealed record EntryRow(
    string Team, string? Club, string Entry, string? Category, TimeSpan? MaxDuration, string? MusicFile,
    int? Order = null, string? Zone = null);

/// <summary>A row that could not be read, with its row number (1 is the header).</summary>
/// <param name="Row">The row number in the sheet.</param>
/// <param name="Reason">Why, in English (the UI shows the count, the log keeps the detail).</param>
public sealed record SkippedRow(int Row, string Reason);

/// <summary>What was read from a registration list.</summary>
/// <param name="Rows">The rows that could be read.</param>
/// <param name="Skipped">The rows that could not.</param>
public sealed record EntrySheet(IReadOnlyList<EntryRow> Rows, IReadOnlyList<SkippedRow> Skipped);

/// <summary>Reads registration lists exported from a registration system or a spreadsheet.</summary>
public interface IEntrySheetReader
{
    /// <summary>Reads a .csv or .xlsx file whose first row names the columns.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The rows.</returns>
    /// <exception cref="EntrySheetException">The file cannot be read as a registration list.</exception>
    EntrySheet Read(string path);
}

/// <summary>A registration list could not be read; the message says why, in English.</summary>
public sealed class EntrySheetException : Exception
{
    /// <summary>Creates the exception.</summary>
    public EntrySheetException()
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">Why.</param>
    public EntrySheetException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">Why.</param>
    /// <param name="innerException">The cause.</param>
    public EntrySheetException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>Reads a registration list (only reads; nothing is changed).</summary>
/// <param name="Path">The .csv or .xlsx file.</param>
public sealed record ReadEntrySheet(string Path) : IQuery<EntrySheet>;

/// <summary>An entry to import, with its music when it was found and imported.</summary>
/// <param name="Row">The row.</param>
/// <param name="Music">The imported music, or <see langword="null"/>.</param>
/// <param name="Zone">
/// The program to add the entry to (at the end), or <see langword="null"/> to
/// leave it out. An entry already in a program stays where it is.
/// </param>
public sealed record EntryToImport(EntryRow Row, AudioAsset? Music, ZoneId? Zone = null);

/// <summary>
/// Adds the teams and entries of a registration list, as one change (one log
/// line, one undo step). A team already in the event is reused by name; an
/// entry the team already has (same title) is left alone, so importing the
/// same list twice adds nothing. Entries are added to the programs given, in
/// the order of <paramref name="Entries"/>.
/// </summary>
/// <param name="Entries">The entries.</param>
public sealed record ImportEntries(IReadOnlyList<EntryToImport> Entries) : ICommand<ImportSummary>, ISetupChange;

/// <summary>What an import did.</summary>
/// <param name="TeamsAdded">New teams.</param>
/// <param name="EntriesAdded">New entries.</param>
/// <param name="TracksAdded">Music attached.</param>
/// <param name="EntriesSkipped">Entries already there.</param>
/// <param name="EntriesScheduled">Entries added to a program.</param>
public sealed record ImportSummary(int TeamsAdded, int EntriesAdded, int TracksAdded, int EntriesSkipped, int EntriesScheduled = 0);

/// <summary>Handles <see cref="ReadEntrySheet"/>.</summary>
/// <param name="reader">Reads the file.</param>
public sealed class ReadEntrySheetHandler(IEntrySheetReader reader) : IQueryHandler<ReadEntrySheet, EntrySheet>
{
    /// <inheritdoc />
    public Task<EntrySheet> HandleAsync(ReadEntrySheet query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        return Task.Run(() => reader.Read(query.Path), cancellationToken);
    }
}

/// <summary>Handles <see cref="ImportEntries"/>.</summary>
/// <param name="session">The open event.</param>
public sealed class ImportEntriesHandler(IEventSession session) : EventCommandHandler<ImportEntries, ImportSummary>(session)
{
    /// <inheritdoc />
    protected override ImportSummary Execute(CompetitionEvent evt, ImportEntries command)
    {
        // Check every row against the rules before changing anything, by
        // trying it on a copy: a bad row must not leave half an import behind.
        var trial = CompetitionEvent.FromSnapshot(evt.ToSnapshot());
        var counts = new Counts();
        foreach (var item in command.Entries)
        {
            Add(trial, item, counts);
        }

        counts = new Counts();
        foreach (var item in command.Entries)
        {
            Add(evt, item, counts);
        }

        return new ImportSummary(counts.Teams, counts.Entries, counts.Tracks, counts.Skipped, counts.Scheduled);
    }

    private static void Add(CompetitionEvent evt, EntryToImport item, Counts counts)
    {
        var row = item.Row;
        var team = evt.Teams.FirstOrDefault(t => string.Equals(t.Name, row.Team.Trim(), StringComparison.OrdinalIgnoreCase));
        TeamId teamId;
        EntryId entry;
        if (team is null)
        {
            teamId = evt.RegisterTeam(row.Team, row.Club);
            counts.Teams++;
        }
        else
        {
            teamId = team.Id;
        }

        if (team?.Entries.FirstOrDefault(e => string.Equals(e.Title, row.Entry.Trim(), StringComparison.OrdinalIgnoreCase)) is { } existing)
        {
            entry = existing.Id;
            counts.Skipped++;
        }
        else
        {
            entry = evt.AddEntry(teamId, row.Entry, row.Category, row.MaxDuration);
            counts.Entries++;
            if (item.Music is { } music)
            {
                evt.AttachTrack(entry, Path.GetFileNameWithoutExtension(music.FileName), music);
                counts.Tracks++;
            }
        }

        // An entry already in a program was placed by hand: leave it there.
        if (item.Zone is { } zone && evt.FindScheduledZone(entry) is null)
        {
            evt.ScheduleEntry(zone, entry, null);
            counts.Scheduled++;
        }
    }

    private sealed class Counts
    {
        public int Teams { get; set; }

        public int Entries { get; set; }

        public int Tracks { get; set; }

        public int Skipped { get; set; }

        public int Scheduled { get; set; }
    }
}

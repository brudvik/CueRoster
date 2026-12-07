namespace CueRoster.Application.Reports;

// What a printed report says, already translated. The desktop builds it (it
// knows the language); the writers only lay it out, so a PDF and a CSV of the
// same report always say the same.

/// <summary>How a column's text is aligned.</summary>
public enum ColumnAlign
{
    /// <summary>Left aligned (text).</summary>
    Left,

    /// <summary>Right aligned (numbers and times).</summary>
    Right,
}

/// <summary>How a column's text looks.</summary>
public enum ColumnStyle
{
    /// <summary>Ordinary text.</summary>
    Text,

    /// <summary>Bold text, such as the team name.</summary>
    Strong,

    /// <summary>Quieter text, such as a planned time.</summary>
    Muted,

    /// <summary>A number in the event's colour, such as the running number.</summary>
    Number,

    /// <summary>A small outlined label, such as the category.</summary>
    Tag,
}

/// <summary>How a row stands out.</summary>
public enum RowStyle
{
    /// <summary>An ordinary row.</summary>
    Normal,

    /// <summary>A quieter row, such as an entry that was not played.</summary>
    Muted,

    /// <summary>A row that needs attention, such as an entry over its maximum time.</summary>
    Warning,

    /// <summary>A break in the program, printed as a band across the table: cells are time, label and an optional note.</summary>
    Break,
}

/// <summary>A column of a report table.</summary>
/// <param name="Header">The translated header.</param>
/// <param name="Weight">Its share of the page width, relative to the other columns.</param>
/// <param name="Align">How its text is aligned.</param>
/// <param name="Style">How its text looks.</param>
/// <param name="MarksWarning">Whether a warning row shows a warning sign in this column.</param>
/// <param name="DetailsHeader">
/// The header of the rows' second lines in this column (<see cref="ReportRow.Details"/>), such as
/// "Entry" under "Team and entry". In CSV the second lines become a column of their own
/// with this header, so a spreadsheet can tell them apart; without one they are left out.
/// </param>
public sealed record ReportColumn(
    string Header,
    double Weight,
    ColumnAlign Align = ColumnAlign.Left,
    ColumnStyle Style = ColumnStyle.Text,
    bool MarksWarning = false,
    string? DetailsHeader = null);

/// <summary>A row of a report table.</summary>
/// <param name="Cells">The cell texts, one per column.</param>
/// <param name="Style">How the row stands out.</param>
/// <param name="Note">Free text printed under the row across the whole width; in CSV a last cell.</param>
public sealed record ReportRow(IReadOnlyList<string> Cells, RowStyle Style = RowStyle.Normal, string? Note = null)
{
    /// <summary>
    /// Gets a smaller second line per cell (such as the club under the team),
    /// or <see langword="null"/> for none. Written to CSV only for a column
    /// with a <see cref="ReportColumn.DetailsHeader"/>.
    /// </summary>
    public IReadOnlyList<string?>? Details { get; init; }

    /// <summary>Creates a break row.</summary>
    /// <param name="time">When the break is, such as "10:41–11:00".</param>
    /// <param name="label">What it is called, such as "Break".</param>
    /// <param name="note">A line after it, if any.</param>
    /// <returns>The row.</returns>
    public static ReportRow Break(string time, string label, string? note = null) =>
        new([time, label, note ?? string.Empty], RowStyle.Break);
}

/// <summary>A figure shown in a tile above the body, such as "Start 10:00".</summary>
/// <param name="Label">What it is.</param>
/// <param name="Value">The figure.</param>
/// <param name="Warning">Whether it needs attention (printed in the warning colour).</param>
public sealed record ReportStat(string Label, string Value, bool Warning = false);

/// <summary>The top of the first page.</summary>
/// <param name="Kicker">A short line above the title, such as "Program · Floor A".</param>
/// <param name="Title">The title, normally the event name.</param>
/// <param name="Subtitle">A line under it, such as the date and the hall.</param>
public sealed record ReportHeading(string Kicker, string Title, string Subtitle);

/// <summary>The line at the bottom of every page.</summary>
/// <param name="MadeWith">The words before "CueRoster", such as "Made with".</param>
/// <param name="Printed">When it was printed, such as "Printed 24/04/2027 08:12".</param>
/// <param name="PageFormat">The page number with {0} for the page and {1} for the count, such as "Page {0} of {1}".</param>
public sealed record ReportFooter(string MadeWith, string Printed, string PageFormat);

/// <summary>What fills the pages: a table or a script.</summary>
public abstract record ReportBody;

/// <summary>A table that runs over as many pages as needed, its header repeated.</summary>
/// <param name="Columns">The columns.</param>
/// <param name="Rows">The rows.</param>
public sealed record ReportTable(IReadOnlyList<ReportColumn> Columns, IReadOnlyList<ReportRow> Rows) : ReportBody;

/// <summary>A script read aloud from, one block per line of the program (the speaker's script).</summary>
/// <param name="Items">The blocks in order.</param>
/// <param name="NextPageFormat">The hint at the bottom of a page, with {0} for the next block's summary, such as "Next page: {0}".</param>
/// <param name="AnnouncedLegend">What the tick box means, such as "= announced".</param>
public sealed record ReportScript(IReadOnlyList<ScriptItem> Items, string NextPageFormat, string AnnouncedLegend) : ReportBody;

/// <summary>One block of a script.</summary>
/// <param name="Time">When it is planned, such as "10:06".</param>
/// <param name="Title">The team, or the break's name.</param>
/// <param name="Summary">A short line naming it, used as the next page hint.</param>
public sealed record ScriptItem(string Time, string Title, string Summary)
{
    /// <summary>Gets the label in the event's colour under the time, such as "No. 6".</summary>
    public string? Badge { get; init; }

    /// <summary>Gets a quieter line after the title, such as the category and club.</summary>
    public string? Detail { get; init; }

    /// <summary>Gets what to say, wrapped over as many lines as needed.</summary>
    public string? Text { get; init; }

    /// <summary>Gets the music line, such as "Parade — 2:55".</summary>
    public string? Music { get; init; }

    /// <summary>Gets whether this is a break (printed as a dashed band without a tick box).</summary>
    public bool IsBreak { get; init; }
}

/// <summary>A printable report, already translated.</summary>
/// <param name="Heading">The top of the first page.</param>
/// <param name="Body">The table or script.</param>
/// <param name="Footer">The line at the bottom of every page.</param>
public sealed record Report(ReportHeading Heading, ReportBody Body, ReportFooter Footer)
{
    /// <summary>Gets the figures shown above the body.</summary>
    public IReadOnlyList<ReportStat> Stats { get; init; } = [];

    /// <summary>Gets a line under the table explaining the warning sign, if any.</summary>
    public string? Legend { get; init; }

    /// <summary>Gets a note in a box after the body, such as where times come from.</summary>
    public string? Notice { get; init; }

    /// <summary>Gets the captions of signature lines at the end, if any.</summary>
    public IReadOnlyList<string> Signatures { get; init; } = [];
}

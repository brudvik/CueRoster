using CueRoster.Application.Queries;
using CueRoster.Application.Reports;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.Reports;

/// <summary>
/// The parts every printed report shares, translated: the heading, the
/// footer and planned times. The report builders in this folder use them.
/// </summary>
public static class ReportParts
{
    /// <summary>Builds the heading: the kicker line, the event name and the date with the hall.</summary>
    /// <param name="kicker">The kicker, such as "Program · Floor A".</param>
    /// <param name="eventName">The event name.</param>
    /// <param name="date">The event day, if known.</param>
    /// <param name="hall">The hall, if the report is about one zone.</param>
    /// <returns>The heading.</returns>
    public static ReportHeading Heading(string kicker, string? eventName, DateOnly? date, string? hall)
    {
        var parts = new List<string>();
        if (date is { } day)
        {
            parts.Add(Capitalize(day.ToString("D", Localizer.Culture)));
        }

        if (!string.IsNullOrEmpty(hall))
        {
            parts.Add(hall);
        }

        return new ReportHeading(kicker, eventName ?? string.Empty, string.Join(" · ", parts));
    }

    /// <summary>Builds the footer, with the time of printing.</summary>
    /// <param name="now">The time of printing.</param>
    /// <returns>The footer.</returns>
    public static ReportFooter Footer(DateTime now) =>
        new(
            Localizer.Get("Report_MadeWith"),
            Localizer.Format("Report_Printed", now.ToString("g", Localizer.Culture)),
            Localizer.Get("Report_Page"));

    /// <summary>Gets a line's planned start as text, or an empty text when the zone has no plan.</summary>
    /// <param name="schedule">The zone's schedule.</param>
    /// <param name="line">The line.</param>
    /// <returns>Such as "10:06".</returns>
    public static string Planned(ScheduleView schedule, RunOrderLine line) =>
        schedule.Find(line.Item)?.Planned is { } planned ? TimeText.FormatClock(planned) : string.Empty;

    /// <summary>Gets when a break runs, such as "10:41–11:00", or only its start when its length is unknown.</summary>
    /// <param name="schedule">The zone's schedule.</param>
    /// <param name="line">The break.</param>
    /// <returns>The time, or an empty text when the zone has no plan.</returns>
    public static string BreakTime(ScheduleView schedule, RunOrderLine line)
    {
        if (schedule.Find(line.Item)?.Planned is not { } start)
        {
            return string.Empty;
        }

        return line.BreakDuration is { } length && length > TimeSpan.Zero
            ? $"{TimeText.FormatClock(start)}–{TimeText.FormatClock(start.Add(length))}"
            : TimeText.FormatClock(start);
    }

    /// <summary>Gets when the program is planned to end: the last line's start plus its length.</summary>
    /// <param name="schedule">The zone's schedule.</param>
    /// <param name="lines">The program.</param>
    /// <returns>The planned end, or <see langword="null"/> without a plan.</returns>
    public static TimeOnly? PlannedEnd(ScheduleView schedule, IReadOnlyList<RunOrderLine> lines)
    {
        if (lines.Count == 0 || schedule.Find(lines[^1].Item)?.Planned is not { } start)
        {
            return null;
        }

        var last = lines[^1];
        return start.Add(last.Entry?.TotalDuration ?? last.BreakDuration ?? TimeSpan.Zero);
    }

    /// <summary>Gets the line under a team: the category and the club when it differs from the team name.</summary>
    /// <param name="entry">The entry.</param>
    /// <returns>Such as "Junior team · Harbour Baton Club", or <see langword="null"/>.</returns>
    public static string? CategoryAndClub(EntryView entry)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(entry.Category))
        {
            parts.Add(entry.Category);
        }

        if (Club(entry) is { } club)
        {
            parts.Add(club);
        }

        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }

    /// <summary>Gets the team's club, unless it only repeats the team name.</summary>
    /// <param name="entry">The entry.</param>
    /// <returns>The club, or <see langword="null"/>.</returns>
    public static string? Club(EntryView entry) =>
        entry.Club is { Length: > 0 } club && !string.Equals(club, entry.TeamName, StringComparison.OrdinalIgnoreCase) ? club : null;

    // Long dates in Norwegian start in lower case ("lørdag 24. april 2027"); a heading line starts with a capital.
    private static string Capitalize(string text) =>
        text.Length == 0 ? text : char.ToUpper(text[0], Localizer.Culture) + text[1..];
}

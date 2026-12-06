using CueRoster.Domain.Scheduling;

namespace CueRoster.Domain;

// Planning times (when a program starts, changeovers, break lengths) and the
// speaker's text. None of it changes what plays; it feeds the schedule, the
// hall screen and the speaker's script.
public sealed partial class CompetitionEvent
{
    /// <summary>The longest changeover between two entries.</summary>
    public static readonly TimeSpan MaxChangeover = TimeSpan.FromHours(1);

    /// <summary>The longest break that can be planned.</summary>
    public static readonly TimeSpan MaxBreak = TimeSpan.FromHours(12);

    /// <summary>Sets when a zone's program starts and the changeover between entries.</summary>
    /// <param name="zoneId">The zone.</param>
    /// <param name="startTime">The time of day it starts, or <see langword="null"/> when not planned.</param>
    /// <param name="changeover">The time between two entries; zero to an hour.</param>
    /// <exception cref="DomainException">The zone does not exist, or the changeover is out of range.</exception>
    public void SetSchedule(ZoneId zoneId, TimeOnly? startTime, TimeSpan changeover)
    {
        var runOrder = GetRunOrder(zoneId);
        runOrder.StartTime = startTime;
        runOrder.Changeover = ValidChangeover(changeover);
    }

    /// <summary>Sets how long a break lasts.</summary>
    /// <param name="zoneId">The zone.</param>
    /// <param name="itemId">The break line.</param>
    /// <param name="duration">The length, or <see langword="null"/> when not given.</param>
    /// <exception cref="DomainException">The line is not a break of the zone, or the length is out of range.</exception>
    public void SetBreakDuration(ZoneId zoneId, ProgramItemId itemId, TimeSpan? duration)
    {
        var item = GetRunOrder(zoneId).FindItem(itemId) ?? throw Guard.NotFound("Program item", itemId);
        if (item.Kind != ProgramItemKind.Break)
        {
            throw Guard.NotFound("Break", itemId);
        }

        item.Duration = ValidBreak(duration);
    }

    /// <summary>Sets what the speaker says when the entry is announced.</summary>
    /// <param name="entryId">The entry.</param>
    /// <param name="announcement">The text, or <see langword="null"/> (or blank) for none.</param>
    /// <exception cref="DomainException">The entry does not exist, or the text is too long.</exception>
    public void SetAnnouncement(EntryId entryId, string? announcement) =>
        GetEntry(entryId).Announcement = Guard.OptionalText(announcement, "Announcement");

    /// <summary>Trims noticeable silence at the start and end of a track (see <see cref="Teams.Track.SuggestSilenceTrim"/>).</summary>
    /// <param name="entryId">The entry.</param>
    /// <param name="trackId">The track.</param>
    /// <returns>Whether anything was trimmed.</returns>
    /// <exception cref="DomainException">The entry or track does not exist.</exception>
    public bool TrimSilence(EntryId entryId, TrackId trackId)
    {
        var track = GetEntry(entryId).FindTrack(trackId) ?? throw Guard.NotFound("Track", trackId);
        if (track.SuggestSilenceTrim() is not { } trim)
        {
            return false;
        }

        track.Trim(trim.Start, trim.End);
        return true;
    }

    private static TimeSpan ValidChangeover(TimeSpan changeover) =>
        changeover >= TimeSpan.Zero && changeover <= MaxChangeover
            ? changeover
            : throw new DomainException(DomainErrorCode.InvalidDuration, "The changeover must be between zero and an hour.");

    private static TimeSpan? ValidBreak(TimeSpan? duration) =>
        duration is not { } d || (d > TimeSpan.Zero && d <= MaxBreak)
            ? duration
            : throw new DomainException(DomainErrorCode.InvalidDuration, "A break must last more than zero and at most 12 hours.");
}

using CueRoster.Application.Queries;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;

namespace CueRoster.Desktop.ViewModels;

/// <summary>A team in the Teams page's first column.</summary>
/// <param name="View">The team from the query.</param>
public sealed record TeamItem(TeamView View)
{
    /// <summary>Gets the team name.</summary>
    public string Name => View.Name;

    /// <summary>Gets the club and number of entries.</summary>
    public string Detail
    {
        get
        {
            var entries = Localizer.Count("Teams_Entries", View.Entries.Count);
            return View.Club is { Length: > 0 } club ? $"{club} · {entries}" : entries;
        }
    }
}

/// <summary>An entry in the Teams page's second column.</summary>
/// <param name="View">The entry from the query.</param>
public sealed record EntryItem(TeamEntryView View)
{
    /// <summary>Gets the entry title.</summary>
    public string Title => View.Entry.Title;

    /// <summary>Gets the category, maximum time and whether a speaker text is written.</summary>
    public string Detail
    {
        get
        {
            var parts = new List<string>();
            if (View.Entry.Category is { Length: > 0 } category)
            {
                parts.Add(category);
            }

            if (View.Entry.MaxDuration is { } max)
            {
                parts.Add(Localizer.Format("Program_Max", TimeText.Format(max)));
            }

            if (View.Entry.Announcement is not null)
            {
                parts.Add(Localizer.Get("Teams_HasAnnouncement"));
            }

            return string.Join(" · ", parts);
        }
    }

    /// <summary>Gets the zone it is scheduled in, or that it is in no program.</summary>
    public string ZoneText => View.ScheduledZoneName is { } zone
        ? Localizer.Format("Teams_ScheduledIn", zone)
        : Localizer.Get("Teams_NotScheduled");

    /// <summary>Gets the total playing time.</summary>
    public string DurationText => TimeText.Format(View.Entry.TotalDuration);

    /// <summary>Gets whether the music is longer than the maximum time.</summary>
    public bool IsOver => View.Entry.Overrun is not null;

    /// <summary>Gets whether the entry has no music yet.</summary>
    public bool HasNoMusic => View.Entry.TotalDuration == TimeSpan.Zero;

    /// <summary>Gets whether the entry has music.</summary>
    public bool HasMusic => !HasNoMusic;
}

/// <summary>A track in the Teams page's third column.</summary>
/// <param name="View">The track from the query.</param>
public sealed record TrackItem(TrackView View)
{
    /// <summary>Gets the track title.</summary>
    public string Title => View.Title;

    /// <summary>Gets the original file name and the part that plays.</summary>
    public string Detail => View.Start > TimeSpan.Zero
        ? $"{View.FileName} · {Localizer.Format("Teams_PlaysFrom", TimeText.Format(View.Start), TimeText.Format(View.Start + View.Duration))}"
        : View.FileName;

    /// <summary>Gets the playing time.</summary>
    public string DurationText => TimeText.Format(View.Duration);
}

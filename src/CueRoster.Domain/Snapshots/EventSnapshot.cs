using CueRoster.Domain.Scheduling;
using CueRoster.Domain.Teams;

namespace CueRoster.Domain.Snapshots;

// Plain data copies of an event, used to save and restore it.
//
// Snapshots are the stored format: what is written to event.json inside a
// .cueroster document. They hold only simple values (GUIDs, strings, times),
// so the file is readable and independent of the domain classes. Changing a
// snapshot changes the file format: bump EventSnapshot.CurrentFormatVersion
// and keep older versions readable.

/// <summary>Everything in one event, as plain data.</summary>
/// <param name="FormatVersion">The snapshot format version; see <see cref="CurrentFormatVersion"/>.</param>
/// <param name="Id">The event identifier.</param>
/// <param name="Name">The event name.</param>
/// <param name="Date">The (first) day, if known.</param>
/// <param name="Halls">The halls with their zones.</param>
/// <param name="Teams">The teams with their entries and tracks.</param>
/// <param name="RunOrders">One run order per zone.</param>
/// <param name="Favorites">The event favorites.</param>
/// <param name="ChangeLog">The change log, oldest first.</param>
/// <param name="SetupLocked">Whether the setup is locked for the show (missing in older files: unlocked).</param>
/// <param name="Branding">The organiser's logo and colour (missing in older files: none).</param>
public sealed record EventSnapshot(
    int FormatVersion,
    Guid Id,
    string Name,
    DateOnly? Date,
    IReadOnlyList<HallSnapshot> Halls,
    IReadOnlyList<TeamSnapshot> Teams,
    IReadOnlyList<RunOrderSnapshot> RunOrders,
    IReadOnlyList<FavoriteSnapshot> Favorites,
    IReadOnlyList<ChangeLogEntrySnapshot> ChangeLog,
    bool SetupLocked = false,
    BrandingSnapshot? Branding = null)
{
    /// <summary>The format version written by this version of CueRoster.</summary>
    public const int CurrentFormatVersion = 1;
}

/// <summary>The organiser's logo and colour as plain data.</summary>
/// <param name="LogoHash">The SHA-256 of the logo picture, if there is a logo.</param>
/// <param name="LogoFileName">The logo's original file name.</param>
/// <param name="LogoAccent">The colour picked from the logo, if it has one.</param>
/// <param name="Accent">The colour chosen for the event, if any.</param>
public sealed record BrandingSnapshot(string? LogoHash, string? LogoFileName, string? LogoAccent, string? Accent);

/// <summary>A hall as plain data.</summary>
/// <param name="Id">The hall identifier.</param>
/// <param name="Name">The hall name.</param>
/// <param name="Zones">The zones in display order.</param>
public sealed record HallSnapshot(Guid Id, string Name, IReadOnlyList<ZoneSnapshot> Zones);

/// <summary>A zone as plain data.</summary>
/// <param name="Id">The zone identifier.</param>
/// <param name="Name">The zone name.</param>
public sealed record ZoneSnapshot(Guid Id, string Name);

/// <summary>A team as plain data.</summary>
/// <param name="Id">The team identifier.</param>
/// <param name="Name">The team name.</param>
/// <param name="Club">The club, if any.</param>
/// <param name="Entries">The entries in registration order.</param>
public sealed record TeamSnapshot(Guid Id, string Name, string? Club, IReadOnlyList<EntrySnapshot> Entries);

/// <summary>An entry as plain data.</summary>
/// <param name="Id">The entry identifier.</param>
/// <param name="Title">The entry title.</param>
/// <param name="Category">The category, if any.</param>
/// <param name="MaxDuration">The maximum time, if any.</param>
/// <param name="Tracks">The tracks in playing order.</param>
/// <param name="Announcement">What the speaker says, if written (missing in older files).</param>
/// <param name="Sequence">How the tracks run after GO, if set up (missing in older files).</param>
public sealed record EntrySnapshot(
    Guid Id, string Title, string? Category, TimeSpan? MaxDuration, IReadOnlyList<TrackSnapshot> Tracks,
    string? Announcement = null, SequenceSnapshot? Sequence = null);

/// <summary>An entry's sequence as plain data.</summary>
/// <param name="StartDelay">The wait between GO and the first track.</param>
/// <param name="Transitions">The transitions into the tracks after the first.</param>
/// <param name="FadeOut">The fade at the end of the last track, if any.</param>
/// <param name="CuePoints">The named moments in the tracks.</param>
/// <param name="FadeIn">The fade at the start of the first track, if any (absent in older files).</param>
/// <param name="Curve">The shape of the fades (absent in older files: linear).</param>
/// <param name="Beats">The tempo of tracks that have one (absent in older files).</param>
public sealed record SequenceSnapshot(
    TimeSpan StartDelay, IReadOnlyList<TransitionSnapshot> Transitions, TimeSpan? FadeOut, IReadOnlyList<CuePointSnapshot> CuePoints,
    TimeSpan? FadeIn = null, FadeCurve Curve = FadeCurve.Linear, IReadOnlyList<BeatSnapshot>? Beats = null);

/// <summary>A track's tempo as plain data.</summary>
/// <param name="Track">The track.</param>
/// <param name="Bpm">Beats per minute.</param>
/// <param name="FirstBeat">The first beat's position in the music file.</param>
public sealed record BeatSnapshot(Guid Track, double Bpm, TimeSpan FirstBeat);

/// <summary>A transition into a track as plain data.</summary>
/// <param name="Track">The track it leads into.</param>
/// <param name="Duration">The pause, or the overlap of a crossfade.</param>
/// <param name="Crossfade">Whether the tracks overlap.</param>
/// <param name="Hold">Whether the sequence stops before the track and waits for GO (absent in older files).</param>
public sealed record TransitionSnapshot(Guid Track, TimeSpan Duration, bool Crossfade, bool Hold = false);

/// <summary>A cue point as plain data.</summary>
/// <param name="Id">The cue point's identity.</param>
/// <param name="Track">The track it belongs to.</param>
/// <param name="At">The position in the music file.</param>
/// <param name="Name">What happens.</param>
/// <param name="Kind">What kind of equipment it is for (absent in older files).</param>
/// <param name="Value">A cue number, note or text, if any (absent in older files).</param>
public sealed record CuePointSnapshot(Guid Id, Guid Track, TimeSpan At, string Name, CueKind Kind = CueKind.General, string? Value = null);

/// <summary>A track as plain data.</summary>
/// <param name="Id">The track identifier.</param>
/// <param name="Title">The track title.</param>
/// <param name="Asset">The music file.</param>
/// <param name="Start">Where playback starts.</param>
/// <param name="End">Where playback stops, or <see langword="null"/> for the end of the file.</param>
public sealed record TrackSnapshot(Guid Id, string Title, AudioAssetSnapshot Asset, TimeSpan Start, TimeSpan? End);

/// <summary>A music file reference as plain data.</summary>
/// <param name="ContentHash">SHA-256 of the file, 64 hexadecimal characters.</param>
/// <param name="FileName">The original file name.</param>
/// <param name="Duration">The playing time of the whole file.</param>
/// <param name="Loudness">Integrated loudness in LUFS, if measured (missing in older files).</param>
/// <param name="Peak">Sample peak (1.0 = full scale), if measured.</param>
/// <param name="LeadingSilence">Silence before the music starts, if measured.</param>
/// <param name="TrailingSilence">Silence after the music ends, if measured.</param>
public sealed record AudioAssetSnapshot(
    string ContentHash, string FileName, TimeSpan Duration, double? Loudness = null, double? Peak = null,
    TimeSpan? LeadingSilence = null, TimeSpan? TrailingSilence = null);

/// <summary>A zone's run order as plain data.</summary>
/// <param name="ZoneId">The zone.</param>
/// <param name="Items">The lines in playing order.</param>
/// <param name="StartTime">When the program starts, if planned (missing in older files).</param>
/// <param name="Changeover">The time planned between entries, if set.</param>
public sealed record RunOrderSnapshot(
    Guid ZoneId, IReadOnlyList<ProgramItemSnapshot> Items, TimeOnly? StartTime = null, TimeSpan? Changeover = null);

/// <summary>A run-order line as plain data.</summary>
/// <param name="Id">The line identifier.</param>
/// <param name="Kind">Entry or break.</param>
/// <param name="EntryId">The scheduled entry, for entry lines.</param>
/// <param name="Label">The text, for breaks.</param>
/// <param name="Duration">How long a break lasts, if given.</param>
public sealed record ProgramItemSnapshot(Guid Id, ProgramItemKind Kind, Guid? EntryId, string? Label, TimeSpan? Duration = null);

/// <summary>A favorite as plain data.</summary>
/// <param name="Id">The favorite identifier.</param>
/// <param name="Title">The name shown on the button.</param>
/// <param name="Asset">The music file.</param>
public sealed record FavoriteSnapshot(Guid Id, string Title, AudioAssetSnapshot Asset);

/// <summary>A change-log entry as plain data.</summary>
/// <param name="Timestamp">When the change was made.</param>
/// <param name="Operator">Who made it.</param>
/// <param name="Machine">On which computer.</param>
/// <param name="Zone">While running which zone, if any.</param>
/// <param name="Action">The command name.</param>
/// <param name="Details">The command's values as JSON.</param>
public sealed record ChangeLogEntrySnapshot(
    DateTimeOffset Timestamp, string Operator, string Machine, Guid? Zone, string Action, string Details);

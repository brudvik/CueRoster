using CueRoster.Application.Events;
using CueRoster.Application.Music;
using CueRoster.Application.Playback;
using CueRoster.Application.Scheduling;
using CueRoster.Application.Teams;
using CueRoster.Application.Venues;
using CueRoster.Desktop.Localization;
using CueRoster.Desktop.ViewModels.Infrastructure;
using CueRoster.Domain;

namespace CueRoster.Desktop.ViewModels;

// The demo event: a made-up championship with music generated on the spot,
// so a new user can try the whole show (GO, breaks, overruns, reports)
// before entering a single team. It is built with the ordinary commands,
// exactly as an operator would, and starts unsaved.
public sealed partial class MainViewModel
{
    // Team, club, routine, class (string key), music and maximum time in seconds,
    // floor (0 or 1) and the speaker's text (string key), if any. One overruns on purpose.
    private static readonly (string Team, string Club, string Title, string Class, int Music, int Max, int Floor, string? Text)[] DemoEntries =
    [
        ("Nordlys Drill", "Nordlys DK", "Northern Lights", "Demo_Senior", 72, 90, 0, "Demo_Text1"),
        ("Havnebyen Kadetter", "Havnebyen Batongklubb", "Parade", "Demo_Junior", 58, 60, 0, null),
        ("Sølvørnene", "Østsiden Drill", "Flight", "Demo_Senior", 95, 90, 0, "Demo_Text2"),
        ("Alex Nord", "Elvebyen Batong", "Starlight", "Demo_Solo", 48, 60, 0, null),
        ("Fjordbris", "Fjordbris Drill", "Waves", "Demo_Senior", 80, 90, 0, "Demo_Text3"),
        ("Lysglimt", "Havnebyen Batongklubb", "Sparkle", "Demo_Mini", 45, 60, 0, null),
        ("Aurora Juniorer", "Aurora DK", "Spark", "Demo_Junior", 55, 60, 1, null),
        ("Ida Strand", "Nordlys DK", "Ripples", "Demo_Solo", 50, 60, 1, null),
    ];

    /// <summary>The entry after which the first floor has its break.</summary>
    private const int DemoBreakAfter = 4;

    /// <summary>Gets the command that opens the demo event.</summary>
    public RelayCommand DemoCommand { get; private set; } = null!;

    private async Task OpenDemoAsync()
    {
        if (!await ConfirmDiscardAsync().ConfigureAwait(true))
        {
            return;
        }

        ZoneId[] floors = [];
        await BuildEventAsync(async () =>
        {
            floors = await BuildDemoAsync().ConfigureAwait(true);
            return floors[0];
        }).ConfigureAwait(true);

        IsBackstageOpen = false;
        await RefreshAllAsync().ConfigureAwait(true);
        Navigation.SelectZone(floors[0]);
    }

    private async Task<ZoneId[]> BuildDemoAsync()
    {
        await _context.Send(new CreateEvent(Localizer.Get("Demo_EventName"), NextSaturday())).ConfigureAwait(true);
        var hall = await _context.Send(new AddHall(Localizer.Get("Demo_Hall"))).ConfigureAwait(true);
        ZoneId[] floors =
        [
            await _context.Send(new AddZone(hall, Localizer.Format("NewEvent_FloorName", 1))).ConfigureAwait(true),
            await _context.Send(new AddZone(hall, Localizer.Format("NewEvent_FloorName", 2))).ConfigureAwait(true),
        ];

        var folder = Path.Combine(Path.GetTempPath(), "cueroster-demo-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            for (var i = 0; i < DemoEntries.Length; i++)
            {
                await AddDemoEntryAsync(i, floors, folder).ConfigureAwait(true);
            }
        }
        finally
        {
            // The music is in the media store now; the generated files were only the way in.
            Directory.Delete(folder, recursive: true);
        }

        foreach (var floor in floors)
        {
            await _context.Send(new SetSchedule(floor, new TimeOnly(10, 0), TimeSpan.FromMinutes(1))).ConfigureAwait(true);
        }

        return floors;
    }

    private async Task AddDemoEntryAsync(int index, ZoneId[] floors, string folder)
    {
        var demo = DemoEntries[index];
        var team = await _context.Send(new RegisterTeam(demo.Team, demo.Club)).ConfigureAwait(true);
        var entry = await _context.Send(new AddEntry(team, demo.Title, Localizer.Get(demo.Class), TimeSpan.FromSeconds(demo.Max)))
            .ConfigureAwait(true);

        var file = Path.Combine(folder, $"{index + 1:00} {demo.Team} - {demo.Title}.wav");
        await File.WriteAllBytesAsync(file, DemoMusic.Create(index + 1, TimeSpan.FromSeconds(demo.Music))).ConfigureAwait(true);
        var asset = await _context.Send(new ImportAudio(file)).ConfigureAwait(true);
        await _context.Send(new AttachTrack(entry, demo.Title, asset, null)).ConfigureAwait(true);

        if (demo.Text is { } text)
        {
            await _context.Send(new SetAnnouncement(entry, Localizer.Get(text))).ConfigureAwait(true);
        }

        await _context.Send(new ScheduleEntry(floors[demo.Floor], entry, null)).ConfigureAwait(true);
        if (index + 1 == DemoBreakAfter)
        {
            var pause = await _context.Send(new AddBreak(floors[0], Localizer.Get("Demo_Break"), null)).ConfigureAwait(true);
            await _context.Send(new SetBreakDuration(floors[0], pause, TimeSpan.FromMinutes(15))).ConfigureAwait(true);
        }
    }

    // A day ahead, so the plan is not compared with today's clock while trying things out.
    private static DateOnly NextSaturday()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var days = ((int)DayOfWeek.Saturday - (int)today.DayOfWeek + 7) % 7;
        return today.AddDays(days == 0 ? 7 : days);
    }
}

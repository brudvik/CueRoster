# Architecture

This document describes how CueRoster's code is organised and why. It is kept
up to date as the code changes.

## Goals that shape the design

1. **Playback never fails during a show.** Audio runs on its own thread,
   preloads the next track and is unaffected by a busy UI.
2. **Every change is explicit and logged.** Volunteers may change the run
   order on the day, and organisers must be able to answer for it afterwards.
3. **Runs the same on Windows, Linux and macOS.**
4. **Approachable for contributors.** Small files, documented code, few
   dependencies, all of them with permissive licences.

## Layers

```
CueRoster.Desktop          Avalonia UI, ribbon, themes, localisation
   │                       (composition root: wires everything together)
   ├── CueRoster.Infrastructure   SQLite in .cueroster files, import, storage
   ├── CueRoster.Audio            playback engine and audio devices
   │          │
   └──────────┴── CueRoster.Application   commands, queries, ports
                         │
                  CueRoster.Domain        model and rules, no dependencies
```

Dependencies point inwards only. `Domain` references nothing,
`Application` only `Domain`. `Infrastructure` and `Audio` implement interfaces
(ports) declared in `Application` and do not know each other. These rules are
checked by `tests/CueRoster.Architecture.Tests/LayerDependencyTests.cs`.

## CQRS

- A **command** changes state and returns a result:
  `ICommand<TResult>`, handled by exactly one `ICommandHandler<TCommand, TResult>`.
- A **query** reads state and changes nothing:
  `IQuery<TResult>`, handled by one `IQueryHandler<TQuery, TResult>`.
- The UI only talks to `IDispatcher` (`SendAsync` / `QueryAsync`).

Because every change passes through a command handler, the change log, undo
and redo are added in one place rather than in every view. Such cross-cutting
steps are `ICommandBehavior<TCommand, TResult>` implementations; the
dispatcher wraps each handler in all registered behaviors, the first
registered outermost.

The dispatcher is our own (`Application/Messaging/Dispatcher.cs`). MediatR is
no longer free for commercial use, and the dispatcher is about a hundred
lines, so owning it avoids a licence dependency. For each concrete request
type a typed invoker is built once with reflection and cached; later calls are
a dictionary lookup and a normal method call.

Handlers are registered by scanning an assembly
(`services.AddHandlersFrom(assembly)`); `AddCueRosterApplication()` scans the
Application assembly.

## Domain

| UI term  | Code type          | Meaning                                                  |
|----------|--------------------|----------------------------------------------------------|
| Event    | `CompetitionEvent` | A competition; one `.cueroster` document. Aggregate root. |
| Hall     | `Hall`             | A building or arena.                                     |
| Zone     | `Zone`             | A part of a hall. One PC runs one zone.                  |
| Team     | `Team`             | A squad, team or individual performer.                   |
| Entry    | `Entry`            | One performance, optionally with a maximum time.         |
| Track    | `Track`            | One music file in an entry, optionally trimmed.          |
| Program  | `RunOrder`         | The ordered lines (entries and breaks) of one zone.      |
| Favorite | `Favorite`         | A track always ready (break music); per event or per PC. |
| –        | `AudioAsset`       | A music file identified by its SHA-256 content hash.     |
| –        | `ChangeLog`        | Append-only record of every change to the event.         |

Two names differ from the UI on purpose: `Event` is a reserved word in some
.NET languages, and `Program` clashes with the application entry point.

**One aggregate.** Everything in an event is changed through
`CompetitionEvent`, which is split into partial files by area (venues, teams,
scheduling, favorites). Child entities have internal setters, so rules that
span several parts always hold: unique names, an entry scheduled at most once
in the whole event, and run orders cleaned up when teams, entries, zones or
halls are removed. A method either completes or throws `DomainException`
without changing anything. The exception carries a `DomainErrorCode`, which
the UI translates (resource key `Error_<Code>`), so the domain contains no
user-facing text.

**Read-only collections.** Lists are exposed as read-only wrappers, so they
cannot be cast back and changed behind the aggregate's back. This matters
most for the change log, which must stay append-only.

## The open event and the change log

`IEventSession` holds the event that is open (one at a time, like a document),
the current operator (`OperatorContext`: name, machine, zone) and whether
there are unsaved changes. Handlers derive from `EventCommandHandler` or
`EventQueryHandler`, which fetch the open event and fail with
`NoEventOpenException` when there is none.

Commands that change the event implement the marker `IEventChange`. The
`ChangeLogBehavior` pipeline step runs after the handler and, if it
succeeded, appends a `ChangeLogEntry` (time from `TimeProvider`, operator,
machine, zone, command name and the command as JSON) and marks the session
as changed. Failed commands change nothing and are not logged. Setting the
operator is itself logged, so the log shows who was at the controls when.

### Lock and undo

Three command behaviors run in order around every handler:

1. `SetupLockBehavior` refuses `ISetupChange` commands (event details, halls,
   zones, teams, entries, music) while `CompetitionEvent.IsSetupLocked` is set.
   It runs first, so a refused command changes nothing and logs nothing.
2. `UndoBehavior` snapshots the event before each `IEventChange` and, if the
   command succeeds, records the step in `UndoHistory`. Creating an event,
   setting the operator and locking or unlocking are not undoable.
3. `ChangeLogBehavior` writes the log line.

Undo puts back an earlier snapshot in place (`CompetitionEvent.RestoreState`),
keeping the change log and the lock, and logs an `Undo` line naming what was
undone. Snapshots instead of inverse commands mean every command is undoable
and nothing can drift from the domain rules.

## Documents and music files

An event is saved as one `.cueroster` file, a ZIP archive like `.docx`:

```
manifest.json          format name and version, saving application, time
event.json             the event as an EventSnapshot (readable JSON)
media/<hash>.<ext>     each music file (and the organiser's logo) once, named by its SHA-256
```

- **JSON, not an embedded database.** An event is small, JSON needs no native
  libraries on any platform, and the file stays readable when something must
  be investigated. (The concept proposed SQLite; this was simpler and safer.)
- **Snapshots are the format.** `CompetitionEvent.ToSnapshot()` produces plain
  records (`Domain/Snapshots`), and `FromSnapshot()` rebuilds the event,
  checking every domain rule, so a damaged or hand-edited file fails clearly
  instead of producing an inconsistent event. Changing a snapshot record
  changes the file format: bump the version and keep old versions readable.
- **Safe saving.** The document is written to a temporary file next to the
  target and then moved over it, so a crash never leaves half a document.
- **Music by content.** `IMediaStore` (`FileMediaStore`) keeps files in a
  local folder named by SHA-256, so each file exists once per computer.
  Playback reads only from this store, never from a USB stick or the ZIP.
  When a document is opened, its music is extracted into the store and each
  file's hash is checked against its name, so damage is detected.
- **Missing music does not block saving.** `SaveResult.MissingAudio` lists it,
  and validation shows the affected tracks. `SaveResult.Size` is the file's
  size, shown in the status bar.
- **The logo travels like music.** `EventLogo` (Domain/Branding) holds the
  logo's hash, file name and the colour picked from it; the event's own colour
  overrides it. Both are an optional `BrandingSnapshot`, so older files open
  without one. `ImportLogo` checks the picture with `ILogoReader`
  (`LogoReader`, SkiaSharp: PNG, JPEG or WebP, at most 8000 pixels a side,
  40 megapixels and 20:1, against decompression bombs) before it is stored.
  A logo that came inside a document never went through that, so
  `GetEventBranding` checks its header again (`ILogoReader.IsUsable`) and
  leaves out one that fails, before it is previewed or printed.

Opening and saving are commands (`OpenEvent`, `SaveEvent`) but not
`IEventChange`, so they do not appear in the change log.

### Zone packages

`ZonePackage.Create` (Domain/Snapshots) cuts an event snapshot down to one
zone: its hall with only that zone, its run order, the teams and entries in it,
every favorite and the whole change log. The package keeps the event's
identity. `SaveZonePackage` writes it with the normal document store, so it
carries only the music that zone needs; the open event is not changed.

`MergeZonePackage` brings a returned package's change log back: the package
must have the open event's identity, only lines logged on the package's own
floor are taken (at most 50,000, with a size limit, so the organiser's
document stays small enough to open), and `ChangeLog.Merge` adds those it
does not have yet (records compare by value) and keeps the log in time order.
Only the log comes back, never the package's program, so a floor cannot
overwrite the organiser's plan. It is not undoable: undo never touches the log.

### New events from earlier ones

`CreateEventFrom` opens an earlier document and starts a new event from its
snapshot with a new identity, name and date, an empty change log and no
setup lock; the teams and run orders come along only when asked. The file
name, not the path, is logged (`JsonIgnore` on the path), because a path can
show the user's name.

### Recovery points

While an event has unsaved changes, the desktop sends `SaveRecoveryPoint`
every 20 seconds. `IRecoveryStore` (`JsonRecoveryStore`) keeps one JSON file
per event with the snapshot, its file path and where the player stood. Saving
or closing removes it, and so does a normal exit; only a crash leaves one
behind. At start, `GetRecoveryPoints` lists them and `RecoverEvent` opens one
as unsaved and cues the player on the same line.

### Registration lists

`IEntrySheetReader` (`Infrastructure/Import`) reads .csv (`CsvParser`) and
.xlsx (`XlsxParser`, the first worksheet, through `System.IO.Compression`
and `XmlReader` with DTDs prohibited) into `EntryRow`s, mapping columns by
their header in English or Norwegian. `MusicMatcher` pairs rows with files in
a folder, by file name only (so a list cannot point outside the folder). The
desktop imports the music with `ImportAudio` and then sends one
`ImportEntries`, which tries every row on a copy of the event before changing
the real one.

### Reports

A `Report` (`Application/Reports/ReportModel.cs`) is translated content with
no layout: a heading (kicker, title, subtitle), stat tiles, a body (a
`ReportTable` of columns and rows, or a `ReportScript` of speaker items), a
legend, a notice, signature lines and a footer. The desktop builds it
(`Desktop/Reports`), because only it knows the language; `ExportReport` adds
the event's logo and colour (`ReportBranding`).

`ReportWriter` (`Infrastructure/Reports`) writes CSV (UTF-8 with BOM,
semicolons, formula-like cells prefixed with an apostrophe against CSV
injection) or PDF. The PDF is drawn with SkiaSharp's PDF backend
(`Reports/Pdf`), with the Inter font built in (cut down to Latin, see
`Reports/Fonts/README.md`) and a system font as fallback for other scripts:

- Content becomes `PdfBlock`s that know their height. `PdfPaginator` places
  them on pages before anything is drawn, repeats the table header on every
  page and never splits a block, so the footer can say "Page 2 of 3".
- `PdfChrome` draws the coloured band, the heading with the logo (or
  CueRoster's), the compact heading of later pages and the footer.
- `PdfAccent` darkens a light colour until text in it has 4.5:1 contrast on
  white, so any logo colour stays readable.

The demo event's music is made by `DemoMusic` (`Application/Music`): chords
as 16-bit WAV, generated on the spot, so the demo carries no one's copyright.

## Audio

Playback must never fail during a show, on any of three platforms, so the
audio stack is small and owned by the project:

```
CueRoster.Audio (C#)            ports from Application.Playback
   │  LibraryImport, SafeHandles
native/cueroster_audio.c        ~20 functions, opaque handles, UTF-8 paths
   │
native/miniaudio/miniaudio.h    miniaudio 0.11.26 (public domain / MIT-0)
```

- **Why a C wrapper.** miniaudio's structs are large and differ per platform;
  binding them from C# would tie .NET code to struct layouts. The wrapper
  keeps them in C and exposes only handles and numbers.
- **Ports** (`Application/Playback`): `IAudioProbe` (length of a file, no
  device needed), `IAudioDevices`, `IAudioOutputFactory` → `IAudioOutput` (one
  device) → `IAudioClip` (one streamed file: play, pause, seek, volume, fade).
  The show logic will use these ports, so it can be tested with fakes.
- **Paths with æøå.** The wrapper converts UTF-8 to UTF-16 on Windows before
  opening files; a test plays a file named `Lydprøve æøå – Nordlys.wav`.
- **Building.** `native/build.ps1` (Windows, MSVC, static runtime) and
  `native/build.sh` (Linux `.so`; macOS universal `.dylib`) write to
  `src/CueRoster.Audio/runtimes/<rid>/native/`. Binaries are not committed;
  CI builds them on each platform. `NativeLibraryResolver` loads the right one.
- **Import.** `ImportAudio` copies a file into the media store and probes the
  stored copy's length, giving an `AudioAsset` to attach to an entry.

### AAC (.m4a)

miniaudio decodes mp3, wav and flac. AAC goes through the operating system:
`native/cueroster_osdecode.c` uses Media Foundation on Windows and Audio
Toolbox on macOS, decoding the whole file to 16-bit PCM and playing it from a
memory buffer (`cra_sound_load` falls back to it when miniaudio cannot open a
file; `cra_probe_length` likewise). Linux has no AAC decoder, so
`FfmpegFallback` converts the file to a cached FLAC copy with ffmpeg, when
installed, and retries. Event files always keep the original.

### Loudness

`native/cueroster_loudness.c` measures integrated loudness (BS.1770-4: K-
weighting, 400 ms blocks, absolute and relative gates) and the sample peak.
`ImportAudio` stores the result on the `AudioAsset` as `Loudness`; older
files are measured after opening (`MeasureMissingLoudness` reads off the UI
thread, `ApplyLoudness` writes on it). `Loudness.Gain` brings a track to
-14 LUFS, raising quiet tracks only within their peak headroom. The player
sets that as the clip's volume; fades use miniaudio's separate fader, so the
two never interfere.

### Master bus, meters and waveforms

`native/cueroster_master.c` runs on the audio thread after miniaudio has
mixed every sound (the engine's `onProcess` hook): a three-band equaliser
(low shelf 100 Hz, peak 1 kHz, high shelf 8 kHz, ±12 dB), the master volume
and peak/RMS level collection. The UI thread writes settings and reads
levels through plain volatile fields, never a lock, so it can never make the
audio thread wait. `ShowPlayer.SetMixer` applies the machine's saved
settings to every output it opens; the preview output stays untouched.
`native/cueroster_waveform.c` decodes a file into peaks per slice; the
`WaveformCache` keeps them by content hash while the application runs.

## The show

`ShowPlayer` (Application/Playback) runs one zone's music. The program is
flattened into **cues**, one per track (an entry with three tracks is three
cues; a break or an entry without music is one silent cue), so GO, back and
skip are index moves. The cursor stores the program line and track number,
not an index, so it stays put when volunteers reorder the program.

- **GO** stops what plays, starts the next cue at its start point and moves
  the cursor. If the music cannot be played, the cursor does not move.
- **Favorites and single tracks** never touch the cursor; a favorite fades
  out the playing track. After break music, GO continues the program.
- **End points**: `PlaybackTicker` calls `Tick()` every 40 ms on a timer
  thread, which stops a track at its end point and releases finished fades.
- **Preloading**: the next cue's file is opened ahead of time.
- **Thread safety**: one lock around all state; the audio itself runs on the
  audio library's thread, so a busy UI never stutters the music.
- Playback commands (`Go`, `StepBack`, `PlayFavorite`, ...) are commands
  without `IEventChange`: they change what is heard, not the event.

## This computer's settings

Some choices belong to a computer, not to an event: language, light or dark,
sound output, the operator's name, favorites kept on this computer, and which
zone it ran in each event. They live in `MachineSettings`
(`Application/Settings`), behind `IMachineSettingsStore`, kept as JSON in the
local application data by `JsonMachineSettingsStore`. Settings commands are not
`IEventChange`: they never reach the change log and never mark the event as
changed. A damaged file must never stop the app on the day of a show, so it is
set aside and defaults are used.

### Preview

`PreviewPlayer` is a second, independent player on its own `IAudioOutput`,
for listening ahead on headphones. It refuses to play until a preview output
is chosen that is plugged in and differs from the show's output, because
falling back to the default device could play into the hall.

## Desktop

**MVVM without a library.** View models derive from our own `ViewModelBase`
and use `RelayCommand` (disabled while running, so GO cannot be double
fired). They talk only to `IDispatcher`, through `UiContext`, which also turns
expected errors (`DomainException`, `AudioException`, document and file
errors) into translated messages. Dialogs and file pickers are behind
`IUserInteraction`, so view models never touch windows.

**Refreshing.** After every command the session raises `Changed`; the main
view model then re-reads everything through queries (`GetDocumentState`,
`GetEventOverview`, `GetRunOrder`, `GetTeams`, ...). The playback panel polls
`GetPlaybackStatus` ten times a second for the clocks.

**Layout** (`MainWindow.axaml`): ribbon (`Views/RibbonView`) on top, navigation
pane left, the current page (program, Teams or change log) on the desk, the
playback panel right, status bar below, and the File page
(`Views/BackstageView`) covering everything when open.

**Our own ribbon.** `RibbonButton` and `RibbonGroup` (`Controls/`) are styled in
`Themes/Ribbon.axaml`; the tabs are a `ListBox` with its own item theme. Icons
are vector paths in `Themes/Icons.axaml`.

**Safety during the show.**
- Choosing a zone in the navigation pane only shows its program; the zone
  this computer plays is chosen in the playback panel (and logged), so
  browsing can never redirect GO.
- Space (GO) and Escape (fade out) are caught before any control sees them,
  but never while typing in a text field.

- **Theme:** `Fluent2Theme` plus `Themes/BrandResources.axaml`, which defines
  every brand colour for both `Light` and `Dark`. The app follows the OS
  setting by default.
- **Localisation:** `Localization/Strings.resx` (English, neutral) and
  `Strings.nb.resx` (Norwegian Bokmål), read by `Localizer` and used in XAML
  through `LocalizeExtension`. A test checks both files have the same keys.
- **Start-up options:** `--lang en|nb` and `--theme system|light|dark`, so
  both languages and modes can be checked without changing OS settings.

## Enforced rules

| Rule                                   | Enforced by                         |
|----------------------------------------|-------------------------------------|
| Public API has XML docs                | Build (CS1591 as error)             |
| No analyzer warnings                   | Build (`TreatWarningsAsErrors`)     |
| Layers only reference inwards          | `LayerDependencyTests`              |
| No code file over 300 lines            | `FileSizeTests`                     |
| English and Norwegian text complete    | `LocalizationTests`                 |

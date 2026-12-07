# Changelog

All notable changes to CueRoster are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.3.0] - 2026-12-07

### Added

- **Printed reports with the organiser's look.** The program, the speaker's
  script and the time report are new PDFs: the event's logo (or CueRoster's)
  and colour at the top, a summary in tiles, the event, day and hall, and
  "Page 1 of 3" at the bottom; a long table repeats its header on every
  page and no row is split between pages. They are drawn with SkiaSharp and
  the Inter font, so Norwegian and other accented names print correctly.
- **Logo and colour** on the Event tab: choose a PNG, JPEG or WebP logo,
  kept in the event file so every computer prints it. The colour is picked
  from the logo, or chosen for the event; a light colour is darkened just
  enough to stay readable.
- **Program for audience** and **Program for judges**: the judges' version
  adds the maximum time and marks music that is too long. The speaker's
  script has large type, a box to tick when a team is announced, who comes
  after each break and what follows on the next page. The time report sums
  up the show and has lines for the sound operator's and the head judge's
  signatures.
- **About CueRoster** (View tab and File page): version and build, author
  and e-mail, source code, licence and what CueRoster is built with, and
  **Copy system info** for bug reports.
- **Try the demo event**: a made-up championship with two floors, a break
  and an overrun, with music generated on the spot, to try everything before
  entering your own teams.
- **Start from an earlier event** in the new-event dialog: the halls,
  floors, favorites, logo and colour come along, and the teams, entries and
  music if wanted; the change log and the setup lock start empty.
- **Bring back zone package**: a returned zone package's change log is added
  to the organiser's event (only new lines, in time order), so the time
  report covers every floor. The package's program is not copied.
- Team, club, hall and class names are offered as you type: the open event's
  first, then names remembered from earlier events on this computer.
  **Forget remembered names** in the settings wipes them.
- The status bar and the File page show the size of the saved file, and so
  does the message after saving a zone package.

### Changed

- The reports' PDF writer is replaced: the hand-written PDF with the
  built-in Helvetica font is gone, together with its Windows-1252 limits.

### Fixed

- The release notes on GitHub hold the version's changelog section again
  instead of only the title.
- Creating an event with several floors no longer asks which floor this
  computer plays while the floors are still being made.
- A damaged line in the change log can no longer stop the time report from
  being printed.

### Security

- A logo that comes inside a document is checked from its header before it
  is shown or printed, so a picture made to unpack into billions of pixels
  is left out instead of using all memory. Logos may not be thin strips.
- Bringing back a zone package takes only lines logged on that package's
  floor, with limits on how many and how long, so a damaged or forged
  package cannot swell the organiser's event beyond what can be opened.
- Remembering names can no longer turn a successful save or open into an
  error when the names file is locked.

## [0.2.0] - 2026-12-07

### Added

- When an entry gets its second track, CueRoster asks whether the tracks
  play straight after each other on one GO (a plain sequence) or each on its
  own GO.
- A **Test sound** button next to each sound output in the settings plays a
  short chime on it, and a warning shows when the preview or warm-up output
  is the show's own output.
- **New event** asks for the name, date, hall and number of floors, and makes
  the hall and its floors at once. **Name and date** on the Event tab sets
  the date of an existing event.
- An empty program shows the first steps (teams, music, program, sound
  check), each ticked off when done and with a button for doing it.
- **Add all to program** adds every entry not yet in a program, in the order
  the teams were entered.
- Import reads optional **start number** and **floor** columns, puts the
  entries straight into the programs in running order, and lists the
  entries that still have no music. A music file may be named without its
  extension.
- Music files can be dragged onto an entry on the Teams page or in the
  program, and an entry without music has an **Add music** button wherever
  it is shown.
- Every line on the Check page has a button that fixes it or goes where it
  can be fixed, and a double-click opens the entry or zone.
- Feature pages and screenshots for the new event dialog, the first steps
  of an empty program and Run the show; the other screenshots show the
  new ribbon and settings.

### Changed

- While nothing plays, the card above GO says what GO does next: the next
  team, the next track of a team that is not done (with a warning border),
  an empty program or the end of it. GO is greyed out when there is nothing
  to start.
- Escape must be pressed twice, within two seconds, to fade out. The first
  press shows "Press Esc again to fade out", so a stray Escape never fades a
  team's music.
- A new hall, team, entry or track is selected at once, so the button for
  the next step works without another click.
- A new break asks for its length and goes after the selected line; a
  zone's first plan offers a changeover of 2:00.
- The category of an entry offers the categories already used, and still
  takes a new one.
- The Norwegian text uses the words of the sport: stevne (event), gulv
  (zone), øvelse (entry), låt (track), ton ut (fade out), tekst til speaker,
  fil for ett gulv (zone package) and fjern stillhet (trim silence), with
  grammar and gender to match.
- An import list may call the music column Song (or Låt).
- **Show advanced features** in the settings, off on a new computer, shows
  the show outputs, standing by for another computer and sequence cue
  points and beats. Hidden, they keep working. A computer that already has
  show outputs set up keeps them in view after the update.
- "Equal loudness (EBU R128)" is now "Play all music equally loud", with the
  details in its tooltip.
- **Prepare** and **Run the show**: a switch at the top right (or F5).
  Running the show hides the ribbon, the navigation and everything that
  edits, shows the program of the zone this computer plays with the next
  team in large type, and keeps GO, the playback buttons and the favorites.
  The program then fills the whole desk instead of sitting on a sheet with
  margins. The switch sits in a recessed track like the tabs beside it, with
  an icon per mode and a dot while the show runs.
- The pause button shows play, and is called Resume on the ribbon, while
  the music is paused, so the operator sees how to go on.
- A click on a favorite opens its choices (play now, rename, remove)
  instead of playing at once, so a stray click never cuts into the show.
  Ctrl+1 to Ctrl+9 still play at once, and the menu shows the key.

### Fixed

- The schedule no longer says the show is hundreds of minutes ahead or
  behind on another day than the event's: the delay is shown only on the
  event's date, or within three hours for an event with no date.
- An empty program no longer points to a list that is not there, and empty
  states no longer repeat their heading in the text.
- On a narrow window the NEXT and SEQUENCE badges in the program wrap
  instead of running into the playing time.
- The README and the release notes name the Linux download as it is
  published: `CueRosterApp.AppImage`.

## [0.1.0] - 2026-12-06

### Added

- Solution skeleton for .NET 10 with the layers `CueRoster.Domain`,
  `CueRoster.Application`, `CueRoster.Infrastructure`, `CueRoster.Audio` and
  `CueRoster.Desktop` (Avalonia UI 12), plus test projects.
- CQRS foundation in Application: command and query contracts, a dispatcher
  without third-party mediator libraries, and handler registration by
  assembly scanning.
- Desktop shell laid out like Microsoft Word: tab strip, ribbon area,
  navigation pane, page on a desk and status bar.
- English and Norwegian (Bokmål) UI text from resource files, chosen from the
  operating system or with `--lang en|nb`.
- Light and dark mode from brand theme resources, following the operating
  system or set with `--theme system|light|dark`.
- Architecture tests that enforce the layer rules, the 300-line limit per code
  file and identical keys in the English and Norwegian resource files.
- Build settings shared by all projects: warnings as errors, required XML
  documentation, central package management and nuget.org as the only source.
- Continuous integration on Windows, Linux and macOS.
- Project documents: README, LICENSE (MIT), CONTRIBUTING, architecture notes
  and the concept page in `docs/konsept/`.
- Logo assets for light and dark backgrounds in SVG, PNG, ICO and WebP.

- Domain model: `CompetitionEvent` (aggregate root) with halls, zones, teams,
  entries, tracks, run orders per zone and event favorites. Rules enforced in
  the domain: unique names where needed, an entry scheduled at most once in
  the whole event, optional positive maximum time per entry, valid track trim
  points, and clean-up of run orders when teams, entries, zones or halls are
  removed.
- Strongly typed identifiers for every entity, based on version 7 GUIDs.
- Audio files referenced by content (SHA-256), so identical files are stored
  once and survive being moved between PCs.
- Append-only change log in the event: every change is recorded with time,
  operator, machine, zone, command name and its values as JSON.
- Commands for events, halls, zones, teams, entries, tracks, run orders,
  favorites and the current operator; queries for the run order, an event
  overview, validation issues and the change log.
- Command pipeline (`ICommandBehavior`) in the dispatcher; the change log is
  written by one pipeline step, so no command can forget to log itself.
- Event session holding the open event, the operator, its file and
  unsaved-changes state.
- `.cueroster` documents: a ZIP archive with a manifest, the event as JSON and
  each music file once. Saving goes through a temporary file, so a crash never
  leaves a half-written document; opening checks the format version and every
  domain rule.
- Local media store that keeps music files by SHA-256, so each file exists
  once per computer; music extracted from a document is verified against its
  hash.
- `OpenEvent` and `SaveEvent` commands ("Save" and "Save as"); music missing
  on the computer is reported but does not block saving.
- Snapshots (`ToSnapshot` / `FromSnapshot`) as the stored format of an event.
- Audio engine on miniaudio 0.11.26 through a small native wrapper
  (`native/cueroster_audio.c`) with own C# bindings: streamed playback, pause,
  seek, volume, fade, device list and file length without a sound device.
  File paths with Norwegian characters work on every platform.
- Native build scripts for Windows (`native/build.ps1`) and Linux/macOS
  (`native/build.sh`, universal binary on macOS); CI builds the native
  library on each platform before testing.
- `ImportAudio` command: stores a music file by content and reads its length.
- Third-party notices.
- Show logic (`ShowPlayer`): GO through a zone's program track by track,
  breaks passed silently, back and skip, jump to a line, single tracks,
  favorites that fade out the playing track and keep the place in the
  program, pause, stop with fade, start and end points honoured, and the next
  track preloaded. The cursor follows its line when the program is reordered
  during the show.
- Live playback status: elapsed and remaining time, and the time used by the
  whole entry against its maximum time.
- Playback commands and `GetPlaybackStatus`; playback is not logged as a
  change to the event.
- Main window with our own ribbon (Home, Event, Teams, Program, View) and a
  File page (backstage) for new, open, save, save as and close.
- Navigation pane with halls and zones; program page showing a zone's run
  order with the next line marked, a play button per track and the entries
  not yet scheduled; Teams page with teams, entries and music side by side;
  change log page.
- Playback panel: the zone this computer runs, now playing with large clocks,
  a max-time meter that turns to the warning colour when over, GO with what
  comes next, back, pause, fade out, stop, skip, and the favorites.
- Keys: Space is GO and Escape fades out anywhere in the window (never while
  typing); Ctrl+N, Ctrl+O, Ctrl+S and Ctrl+Shift+S.
- Asks to save unsaved changes before closing, opening or creating an event.
- Errors from rules, music and files are shown as translated messages.
- Opens a `.cueroster` file given on the command line ("open with").
- Queries for teams, favorites and the document state; `CloseEvent` command.
- Light, dark or system mode from the View tab.

- Settings for this computer (language, light or dark, sound output, the
  operator's name), kept in `settings.json` in the local application data and
  never in the event. A damaged settings file is set aside and defaults used.
  The sound output is stored by name, so it survives devices being plugged in
  in a different order, and falls back to the system default when unplugged.
- Settings section on the File page; a new language is used from the next start.
- Favorites for this computer ("This computer"), listed under the event's
  favorites and available whatever event is open.
- Zone choice on open: an event with several zones asks which zone this
  computer runs; the answer is remembered per event on this computer.

- Zone packages ("Save zone package" on the Event tab and the File page): a
  `.cueroster` file with one zone, its program, the entries in it with their
  music, all favorites and the full change log. The event keeps its identity,
  so the receiving computer remembers its zone.

- Setup lock for the show (Home tab, "Show day"): while locked, the event
  details, halls, zones, teams, entries and music cannot be changed; the
  program and favorites can, and everything is logged. Unlocking asks first
  and is logged. The lock is saved in the event file. A badge in the status
  bar shows it.
- Undo and redo (Ctrl+Z, Ctrl+Y) for every change to the event's content. Undo
  and redo are themselves logged; the change log is never rewritten. Undoing a
  setup change is refused while the setup is locked.
- The program line that is playing cannot be removed.

- AAC music (.m4a, .aac): decoded with the operating system's own decoder
  (Media Foundation on Windows, Audio Toolbox on macOS) into memory, so no
  third-party codec is shipped and playback never waits on the disk. On Linux
  the file is converted to FLAC with ffmpeg, if installed, and cached per
  computer. The original file is what the event keeps.

- Autosave for crash recovery: every 20 seconds, unsaved changes are copied to
  a recovery point in the local application data (the event only; its music
  is already in the media store). After a crash, the next start offers to
  recover the event, unsaved, with the player standing on the same program
  line. Saving, closing or a normal exit removes the recovery point.

- Same loudness for all music: each file's integrated loudness (ITU-R
  BS.1770 / EBU R128) and sample peak are measured when it is imported, and
  tracks and favorites play at -14 LUFS. A quiet track is raised only as far as
  its peak allows, so nothing clips. Music from older files is measured in the
  background when the event is opened. Can be turned off in the settings.

- Import entries from a registration list (.csv or .xlsx; Teams tab). The
  first row names the columns in English or Norwegian (Team/Lag, Club/Klubb,
  Entry/Innslag, Category/Klasse, Max time/Maks tid, Music file/Musikkfil).
  CSV may be comma, semicolon or tab separated, in UTF-8 or Windows-1252.
  Music is found in a chosen folder by the named file, or by a file name that
  contains the team and the entry. Existing teams are reused and existing
  entries left alone, so importing twice adds nothing. The import is one
  change in the log and one undo step, and a bad row changes nothing.
  .xlsx files are read with the .NET libraries only, defensively (no DTDs,
  size limits, no formulas run).

- Print and export (Program tab and the File page): the program of a zone as
  a PDF for the speaker and judges (numbered entries, breaks in grey, entries
  over their maximum time in red), and the change log as PDF or CSV. PDFs are
  written without a library (A4, built-in Helvetica, Norwegian letters);
  CSV opens directly in Norwegian Excel and cells that look like formulas are
  neutralised.

- Preview on headphones: a second sound output, chosen in the settings, plays
  a track (trimmed as in the show) so only the operator hears it. It never
  touches the show, must be chosen deliberately, and cannot be the hall's
  output. A line under the transport buttons shows what is previewing.
- A sound card that is unplugged during the show is noticed at once: the
  music stops cleanly, a warning in the playback panel names the output, and
  CueRoster takes it back by itself when it is plugged in again. A team that
  was cut off is GO's next cue again. Until then the operator can choose to
  play on the system's default output; CueRoster switches back once the
  chosen output returns and nothing is playing.
- Planned times: each zone can have a start time and a changeover between
  entries, and breaks a length. The program shows when every line is planned
  to start (an entry takes its maximum time, or its music when it has none)
  and when the program ends. During the show the playback panel says how far
  behind or ahead of the plan the zone is, and the program shows the times
  now expected. Planned times can be changed while the setup is locked.
- Music check: silence at the start and end of a music file is measured
  with its loudness. When music is added, silence of a second or more at the
  start (two at the end) is offered for trimming at once, keeping a little of
  it, and an entry that is now over its maximum time is told.
- A richer player: the waveform of the music with the play position, the
  parts cut off by start and end points, and a line where the maximum time
  runs out (click to jump when paused, or for single tracks and favorites);
  a stereo level meter with peak hold; and a Sound section with master
  volume and a three-band equaliser with presets for common halls, saved on
  this computer.
- The change log shows each change's names, titles and lengths ("Fanfare ·
  Fanfare.wav · 0:08") instead of the raw values; the tooltip still has them.
- The check page shows an icon for every kind of problem, so the rows line up.
- The "next" badge is hidden on the line on the floor; its next track is
  shown in bold.
- Fixed: the break countdown did not turn to the warning colour (the clock
  and the card in the playback panel, and "Over time" on the hall screen),
  and a break left an empty line on the hall screen.
- Icons from Microsoft's Fluent UI System Icons (MIT), the set Office and
  Windows 11 use, in place of the hand-drawn ones.
- Sound check (Home tab):
  - Plays the first 10 seconds of every track in the zone's program on the
    headphones, one after the other, so a wrong, silent or distorted file is
    found before the event.
  - The operator can go back, skip, stop and mark tracks that sound wrong;
    the marked ones are listed when the window closes.
- Break countdown: a break with a planned length counts down once GO has
  passed it.
  - The hall screen shows "Ends in 4:12" (and "Over time" afterwards).
  - The playback panel shows the time left, and turns to the warning colour
    in the last minute: call the next team.
- Installers and updates (Velopack): pushing a version tag builds a Windows
  installer and portable zip, a Linux AppImage and macOS packages (Apple
  Silicon and Intel) and publishes them as a GitHub release. An installed
  CueRoster looks for a new version a minute after start and daily (can be
  turned off under File, Settings), downloads it in the background and
  offers a restart in the status bar; it never restarts by itself. See
  `docs/releasing.md`.
- Warm-up area: a separate sound output (File, Settings) plays a team's
  track while the show goes on ("Warm-up" on the Teams tab). The playback
  panel shows it with a stop button, and the hall screen shows who warms up.
- Standby computer: a second computer with the same event follows the one
  that runs a zone (which shares on the network) and shows that it is in
  step. When the other goes quiet for three seconds, the operator takes over
  with one click: ready for the next cue, or resuming the track that was
  playing from where it was. Nothing is taken over by itself.
- Keyboard shortcuts: Ctrl+1 to Ctrl+9 play the favorites (numbered in the
  list; Ctrl so a stray digit never fades a team's music out), and F1 shows
  every key (also on the View tab).
- Time report: how long every entry's music actually played, when it
  started, its maximum time and any overrun, as PDF or CSV (File page and
  View tab). Every played track is written to the change log as "Music
  played", so the event file itself is the evidence, also after a crash.
- Track editor: set start and end points by dragging handles on a large
  waveform (or typing times with tenths), listen from the start or to the
  last five seconds in the headphones, trim silence with one click, or use
  the whole file.
- Friendly, illustrated empty states everywhere: the playback panel (choose
  a zone, ready for the next team, favorites), the program (no zone, empty
  program, everything scheduled), the Teams page (import or add teams, and
  per column what to do next), the navigation, the change log, the check
  page and a welcome on the hall screen before the program starts.
- Speaker's text per entry (Teams tab, "Speaker's text"), and a speaker's
  script: the zone's program as a PDF with planned times and, under every
  team, the club, the speaker's text and the music titles.
- Reports can print a wrapped note under a row; pages are filled by height.
- Check page ("Check before the show", on the Home and View tabs): entries
  without music or over their maximum time, entries not in a program, empty
  zones, and music with silence, with a Trim button per track and "Trim all".
- Presenter clicker: with the setting on, Page Down is GO and Page Up steps
  back, so the operator can stand by the floor with a wireless clicker.
  Arrow keys are left alone, so moving through a list never starts music.
- Hall screen: a window for a projector or TV with the team on the floor,
  the next team with its expected time, and a "get ready" list of the teams
  after it for the warm-up area, plus the delay. Always dark, it scales to
  any screen; F11 or a double-click toggles full screen. Open it from the
  Home or View tab or the File page, as many as there are screens.
- Sharing on the local network: with the setting on, a computer announces
  its hall screen every second (UDP multicast, never beyond the local
  network), and a hall screen on any other computer can follow that zone,
  also without the event open. Received packets are size-limited, checked
  and shown only as text; nothing received changes an event.
- Sequences: an entry's tracks can run on their own after one GO. A wait
  after GO, a pause or a crossfade between each pair of tracks, a fade at the
  end of the last track and named cue points are set up in the Sequence
  window (Teams tab), on a timeline with the tracks' waveforms: click to set
  the position and listen from it on the headphones, double-click to add a
  cue point, drag a flag to move it. Changes are stored on their own and are
  refused while the setup is locked.
- While a sequence waits, the player shows "Starts in 0:04" or "Next track
  in 0:03"; GO during the wait starts at once. A SEQUENCE badge marks such
  entries in the program and while they play.
- Show signals: GO, waits, track starts and ends, cue points, fades, stops
  and favorites raise a signal with the line, entry and track, for later
  outputs such as a lighting desk (see `docs/show-signals.md`).
- A transition in a sequence can be a stop: the sequence stops after the
  track before and waits for the operator's GO (for a speech, a prize or a
  part without music), then plays on to the end or the next stop. The player
  shows "Stopped – waiting for GO" and the timeline marks the stop.
- While a track of the program plays, the hall screen shows its title, which
  track of how many, how far it has come and a live picture of the music:
  the loudness of the last few seconds as scrolling bars (on the computer
  that plays; screens following another computer show title and progress).
- Sequences can fade the first track in, and a crossfade can follow an
  equal-power curve instead of a straight line, so the music does not dip in
  the middle.
- Cue points have a kind (general, light, sound, effect, video, text) and an
  optional value, such as a cue number for the lighting desk.
- Show outputs (Home tab, Outputs), set up per computer: OSC to any number of
  receivers on the network (unicast to an address and port, never broadcast,
  with a prefix per receiver and the zone and computer in every message, so
  several CueRoster computers can share a network), MIDI notes or MIDI Show
  Control on Windows and Linux, and SMPTE timecode (LTC) on a sound output of
  its own. Each receiver chooses which cue kinds it takes, has a Test button,
  and the window lists the latest signals sent. Only a computer that plays a
  zone sends; a computer on standby sends nothing.
- A text cue point shows its text on the hall screen for eight seconds, such
  as a welcome for the team on the floor; hall screens on other computers
  show it too.
- The player reminds the operator 15 seconds before a sequence stops: "Stop
  in 0:08 – then GO" before a stop that waits for GO, and "The end in 0:08"
  before the end of its last track.
- The Sequence window has undo and redo (Ctrl+Z, Ctrl+Y), zoom (a slider, or
  Ctrl + mouse wheel around the pointer) with the view following the play
  position, and a beat grid per track: found from the music, tapped along
  while listening, or typed in. Beats show on the timeline and cue points
  snap to them.
- A sequence can be copied from another entry (timing by track position;
  cue points and beats for tracks with the same music file), and its timing
  kept as a template on this computer to use for other entries.
- Rehearsal in the Sequence window: the whole run on the headphones from the
  play position, with waits, pauses, stops (waiting for a rehearsal GO) and
  cue points listed as they pass. Optionally the signals go to the show
  outputs too, marked as rehearsal (off by default).
- `docs/connections.md`: diagrams of how CueRoster talks to lighting desks,
  QLab, Companion, MIDI, timecode and hall screens, which cue goes where, and
  several computers on one network; `docs/show-signals.md` lists the OSC
  addresses and arguments, MIDI notes, MIDI Show Control and timecode.
- MIDI on macOS through CoreMIDI: the outputs window lists the Mac's MIDI
  destinations (interfaces, and the IAC driver between programs), and notes
  and MIDI Show Control go to them as on Windows and Linux.
- Feature documentation in `docs/features/`, grouped by area (getting
  started, setting up an event, sequences, running the show, the hall
  screen, show outputs, sharing and records), with screenshots of every
  part of the app in `docs/images/`, taken in English and dark mode with a
  made-up event and synthetic music.

### Changed

- The hall screen has two states. Quiet between performances, with the next
  team as the main news in a card of its own while the floor is empty; and
  active while a team's music plays, with the team and the track filling the
  screen, a breathing "on the floor" mark, the live picture of the music and
  the hall and time kept small; the next team is toned down in the corner.
  A soft glow in the brand colours lies behind both.
- A new start page when no event is open: large tiles for a new event and
  opening one, and smaller ones for what works without an event (hall
  screen, show outputs, settings). The ribbon and navigation pane are hidden
  until an event is open.
- The program page shows the "Not in any program" column only while there is
  something in it.
- The show outputs window has a side menu with a tab each for network (OSC),
  MIDI, timecode and the signal log, saying how each stands; receivers are
  cards with labelled fields, an on/off dot and the cue point kinds as chips,
  and empty tabs say what to do.
- The hall screen listens on the network only after "Find other computers"
  is clicked. Windows' firewall question then comes only for someone who
  uses the network, not every time a hall screen is opened.
- Visual polish:
  - Ordinary buttons have a soft fill, so they no longer look like text
    fields. The default choice in dialogs is brand blue, and so are check
    boxes and sliders, whatever the system's accent colour is.
  - Lists have icon tiles: halls and zones in the navigation pane, and
    teams, entries and tracks on the Teams page. An entry without music
    gets a warning tile and "Missing music" instead of "0:00".
  - The "+ New …" buttons under lists have a plus icon.
  - Time report, change log export, keyboard shortcuts and "follow the
    system" have their own icons.
  - The program list no longer leaves an empty time column when no times
    are planned.
  - The settings no longer cut off long labels or leave an uneven gap.
  - Standby has moved to the bottom of the playback panel.
  - The window title shows unsaved changes as a dot in front.
  - The Norwegian text says "event" throughout, as in the concept.
- Choosing the zone that is already chosen keeps the place in its program.
- Clearer Norwegian wording in several places ("Sett som neste", "spilt manuelt",
  "Ulagrede endringer"); the file filter for music lists AAC.
- The 300-line limit is now enforced for the native C files as well.
- Just opening an event no longer counts as a change: recording who operates
  is still logged, but closing an event that was only opened does not ask
  about saving.
- A saved sound output that is not connected is no longer replaced by the
  system default without a word (the music would come out of the laptop's
  own speakers); it is reported, and the default is used only when the
  operator chooses it.

- The default operator name is the computer's user account instead of
  "Unknown".

### Security

- A cue point's value from an event file is filled into a receiver's own OSC
  cue address only when it is a plain cue number or word, so a crafted file
  cannot use OSC wildcards (`*`, `?`, `[`, `{`) to start every cue in QLab;
  names become address-safe, null characters are removed from every OSC
  string, and control characters from cue values.
- Rehearsals no longer reach MIDI or timecode, which cannot mark them as a
  rehearsal: a MIDI Show Control GO (pyro included) or a timecode jump is
  real.
- MIDI on Windows: a long message the driver has not finished with is no
  longer freed under it (use after free with a slow interface).
- OSC refuses multicast addresses as well as the broadcast address.
- Documents from other computers are read defensively: missing lists,
  duplicate identifiers and durations over a day are refused with a clear
  message instead of crashing; the JSON parts and each music file have size
  limits enforced on what is actually unpacked; only music the event uses is
  extracted.
- Registration lists: cells far to the right and very long texts in .xlsx
  files are ignored instead of exhausting memory, and row numbers in messages
  follow Excel's own.
- Linux: ffmpeg is found only in absolute PATH folders and may read only
  local files in audio containers, so a crafted file cannot make it fetch
  from the network.
- The native library is loaded only from the application's folder, and the
  native decoders cap memory claimed by a file's header.
- A damaged settings file with out-of-range numbers falls back to defaults.

### Fixed

- A rehearsal in the Sequence window fades as the show will: a crossfade
  brings the next track in on the headphones while the last goes out, and the
  fade in and end fade are heard too, with the sequence's curve. Before, a
  crossfade was heard as a cut and fades not at all. The show and the preview
  now share one implementation of curved fades.
- Show outputs never hold up the music: every output (OSC, MIDI, timecode)
  gets the signals on a queue and thread of its own. Before, looking up an
  OSC receiver by name or a slow MIDI driver could stall playback for a
  moment, and a hanging receiver delayed the others.
- Timecode follows a jump in the music: moving the play position sends a new
  `Seeked` signal (OSC `/seek`, MIDI base note + 13), and timecode jumps as
  far. In a sequence, cue points jumped past are not fired all at once, a jump
  back fires them again, and an end fade jumped back from starts over.
- Closing the main window ends CueRoster also when a hall screen is still
  open (it kept running with no main window).
- Timecode stopped whenever the outputs were saved (any edit, or Test), and
  could stay silent after a quick GO following a track's end; it now
  restarts only for its own settings, from where the show is. It also holds
  while the operator pauses (new `Paused` and `Resumed` signals) and stops
  when a favorite takes over.
- Timecode's setting is handed to the audio thread as one atomic word, so on
  ARM processors it can no longer see a new version with old values.
- A MIDI interface unplugged and plugged in again is opened again on Windows
  (errors were ignored, so the dead port was kept).
- An OSC receiver given by name is looked up again after 15 seconds when the
  lookup fails (such as before the network is up), not given up for the
  evening.
- Typing a tempo no longer removes the beat grid on the way ("1", "12" before
  "120") and loses its first beat.
- A sequence template with a crossfade of zero, or longer than allowed, is
  repaired when read instead of being refused when used.
- A sequence's fade in and the incoming track of a crossfade played silent:
  the volume was set to zero and faded "to the volume", but the sound engine
  multiplies the volume by the fade level. Fades now work on the fade level
  alone (0 to 1), and each step of a curved fade names its own start, since
  the engine applies a fade a moment later on its own thread.
- Sound output names could carry the end of another device's name (after a
  hidden null character), so a chosen output was found only while the
  devices were listed in the same order. Names now end where they should,
  and names stored that way are repaired when the settings are read.
- Moving a cue point on the timeline no longer drops its kind and value.
- Messages from the Sequence and outputs windows show over that window, not
  hidden behind it over the main window.
- The level meters showed too little while a hall screen was open: each
  reading of the output's levels starts collecting again, so the two shared
  the music between them. Readings close together are now shared.
- Number fields write decimals the way the UI's language does ("5.0" in
  English), like the times beside them.
- GO after program edits: once a line has played, GO goes to whatever now
  comes after it. Moving a team that is not ready further down no longer
  drags GO along, and an entry added after the end is reached. A line chosen
  with "Set as next" still follows that line.
- Opening or starting another event without closing the first now asks for
  the zone again, instead of silently playing the new event's first zone
  under the old zone's name.
- Undo no longer removes loudness measurements made in the background.
- Changes thrown away with "Don't save" before opening or starting another
  event are no longer offered for recovery at the next start.
- Undo is not offered for a setup step while the setup is locked.
- Preview compares sound outputs by device, not name, and refuses the
  system default while the hall plays to it.
- Registration lists: a time typed as 2:30 in Excel (which stores it as
  2 hours 30 minutes) reads as 2:30 minutes; maximum times outside 10 seconds
  to an hour are reported instead of guessed.
- Sound outputs whose name cannot be read keep their place in the list, so
  choosing an output always opens that output.
- Saving no longer marks the event as saved when it was changed while the
  music was being copied, and the snapshot is taken before copying starts.

[Unreleased]: https://github.com/brudvik/CueRoster/compare/v0.3.0...HEAD
[0.3.0]: https://github.com/brudvik/CueRoster/compare/v0.2.0...v0.3.0
[0.2.0]: https://github.com/brudvik/CueRoster/compare/v0.1.0...v0.2.0
[0.1.0]: https://github.com/brudvik/CueRoster/releases/tag/v0.1.0

# Getting started and the workspace

[All features](README.md)

## The welcome page

![Welcome page](../images/welcome.png)

When no event is open, CueRoster offers to make a **new event** or **open**
one: your own, or one the organiser sent you.

**Try the demo event** opens a made-up championship with two floors, eight
teams, a lunch break and an entry whose music is too long. Its music is made
on the spot (simple chords), so you can press GO, try the reports and look
around before entering a single team of your own. Nothing is saved unless
you save it.

**New event** asks for the event's name, its **date**, the **hall** and how
many **floors** it has. Hall names you have used before are offered as you
type.

![The new event dialog](../images/new-event.png)

The hall and "Floor 1", "Floor 2" and so on are made
at once, and this computer plays the first floor.

**Start from an earlier event** takes last year's file (or any other) as the
starting point: its halls, floors, favorites, logo and colour come along,
and with **Keep the teams, entries and music** also its teams and programs.
The change log and the setup lock start empty, and the earlier file is not
changed. The date matters on the
day: only then does CueRoster compare the program with the clock (a
rehearsal the evening before does not say the show is hours late). The date
can be set or changed later with **Name and date** on the Event tab.

An empty program shows the four first steps: enter the teams, add their
music, set up the program and check the sound. Each step is ticked off when
it is done, and has a button for doing it.

![The first steps of a new event](../images/getting-started.png)

Three things work without an event at all:

- the **hall screen**, following another computer on the network
  ([hall screen](hall-screen.md));
- the **show outputs** this computer sends to lighting, sound and video
  ([show outputs](show-outputs.md)), once **Show advanced features** is
  turned on in the settings;
- the **settings** for sound outputs, headphones, language and look.

## Choosing the zone this computer plays

![Choosing a zone](../images/zone-choice.png)

An event usually has several zones, and each computer plays one of them.
When you open an event with more than one zone, CueRoster asks which zone
this computer plays. You can change it later at the top of the right-hand
panel. The choice belongs to the computer and is not saved in the event, so
the same file works on every computer in the hall.

## The workspace

![The main window](../images/main.png)

The window is laid out like a word processor, so a first-time volunteer
finds their way:

- The **ribbon** at the top has tabs: File, Home, Event, Teams, Program and
  View. Each tab groups its buttons by task.
- The **navigation pane** on the left lists the halls and their zones. Pick a
  zone to see its program.
- The **page** in the middle shows the program, the teams, the change log or
  the check, depending on what you chose.
- The **right-hand panel** is for the show: the zone, what plays now, the
  level meter, the big GO button, the playback buttons, sound, favorites and
  standby ([running the show](running-the-show.md)).
- The **status bar** tells you whether everything is saved, whether the
  setup is locked, the most useful keys and the version.
- The switch at the top right chooses between **Prepare**, with every tool,
  and **Run the show**, with only what the operator needs
  ([running the show](running-the-show.md#run-the-show-mode)).

### The ribbon tabs

**Home**: the show itself (GO, back, skip, pause, fade out, stop),
favorites, saving, undo and redo, and the show-day tools: check, sound
check, hall screen and the setup lock. With advanced features turned on,
**Outputs** sits next to the hall screen.

![Home tab](../images/ribbon-home.png)

**Event**: change the event's name and date, choose the
[logo and colour](setting-up.md#logo-and-colour) of the printed reports, set
the operator's name, save a zone package and
[bring one back](sharing-and-records.md#bringing-a-zone-package-back), and
add, rename or remove halls and zones.

![Event tab](../images/ribbon-event.png)

**Teams**: register and import teams, add entries, open an entry's
sequence and speaker's text, add music, and listen to it on the speakers,
on headphones (preview) or in the warm-up area.

![Teams tab](../images/ribbon-teams.png)

**Program**: add entries and breaks to the zone's program (one by one or
all at once) and order them, set the start time and break lengths, choose which line GO starts next, and
print or export.

![Program tab](../images/ribbon-program.png)

**View**: switch between the pages, open the keyboard shortcuts, **About
CueRoster** and the hall screen, and choose light, dark or the system's look.

![View tab](../images/ribbon-view.png)

## Settings

![The File page with settings](../images/backstage.png)

**File** opens a full page with the usual file commands (new, open, the demo
event, save, save as, zone packages, print and export, close), the event's
details (with the file's size) and the operator's name. The **settings for this computer** are kept on the
computer, not in the event:

- **Language**: English or Norwegian (Bokmål). You can also start with
  `--lang en` or `--lang nb`.
- **Light or dark**, or follow the system. You can also start with
  `--theme light|dark|system`.
- **Sound output**: where the show plays.
- **Preview output**: headphones, so you can listen to a track without the
  hall hearing it.
- **Warm-up output**: speakers in the warm-up area.
- **Test sound** next to each output plays a short chime on it, so you hear
  which speakers or headphones it is. If the preview or warm-up output is the
  same as the sound output, a warning says so: the hall would hear it.
- **Play all music equally loud**: measures every track (EBU R128) and plays
  them at the same loudness, so a quiet recording and a loud one sound alike.
  It is on by default.
- **Presenter clicker**: Page Down is GO and Page Up steps back.
- **Share on the local network**, so hall screens and standby computers can
  follow this computer.
- **Look for new versions by itself**, and **Check for updates** now.
- **Show advanced features**: the [show outputs](show-outputs.md) (OSC,
  MIDI, timecode), [standing by](running-the-show.md#a-standby-computer) for
  another computer, and cue points and beats in
  [sequences](sequences.md). They are hidden on a new computer, so a
  first-time volunteer sees only what a show needs. Hiding them changes only
  what is shown: outputs that are set up keep sending, and cue points keep
  firing. A computer that already had show outputs set up before this switch
  came keeps them in view.
- **Forget remembered names**: CueRoster remembers the team, club, hall and
  class names of events opened or saved on this computer and offers them as
  you type (the open event's own names first). They stay on the computer;
  this button wipes them, for example before lending the computer out.

## About CueRoster

![About CueRoster](../images/about.png)

**About CueRoster** (on the View tab and the File page) shows the version
and the build it came from, who made CueRoster and how to reach them, the
source code, the licence (MIT) and what it is built with. **Copy system
info** puts the version, operating system and .NET version on the
clipboard, to paste into a bug report; it holds no names, paths or event
data.

## Keyboard shortcuts

![Keyboard shortcuts](../images/shortcuts.png)

Press **F1** at any time for the overview. The most important keys:

| Key | Does |
|---|---|
| Space | GO: start the next cue of the program |
| Esc, twice | Fade out what plays |
| Ctrl+1 … 9 | Play favorite 1 to 9 |
| Page Down / Page Up | GO and back from a presenter clicker (turn on in the settings) |
| Ctrl+Z / Ctrl+Y | Undo / redo |
| Ctrl+S | Save |
| F5 | Switch between Prepare and Run the show |
| F11 | Full screen on the hall screen |
| Double-click | A program line: make it next for GO. A team, entry or track: edit it. |

## Updates

When CueRoster is installed with the installer, it checks the project's
GitHub releases a minute after start and then once a day, and downloads a
new version in the background. The new version is used from the next start;
nothing restarts during a show. You can turn this off in the settings and
check by hand instead.

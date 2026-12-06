# Setting up an event

[All features](README.md)

The organiser usually sets up the whole event before the day: halls and
zones, the teams and their music, and a program for each zone.

## Halls and zones

On the **Event** tab, add a **hall** for each building or room and a **zone**
for each floor or stage in it. The navigation pane shows them as a tree,
with how many entries each zone's program has. Halls and zones can be
renamed or removed at any time before the setup is locked.

The same tab renames the event and sets the **operator**: the name written
to the change log with every change made on this computer, such as "Main
desk".

## Teams and entries

![The Teams page](../images/teams.png)

The **Teams** page has three columns: **teams**, the selected team's
**entries**, and the selected entry's **music**. Register a team with its
club, then add entries with:

- a name (such as "Show program") and a category (such as "Senior team");
- an optional **maximum time**, so CueRoster can warn when the music is too
  long;
- the music: one track, or several tracks played as a
  [sequence](sequences.md).

Double-click a team, an entry or a track to edit it.

### Importing a list

**Import entries** reads a `.csv` or `.xlsx` list, such as the sign-up sheet,
whose first row names the columns: Team, Club, Entry, Category, Max time and
Music file (the names may be in English or Norwegian). CueRoster then asks
for the folder with the music files and matches them by name. It tells you
what it found before anything is added, and an entry that is already in the
event is not added twice.

## Music

**Add music** takes `.mp3`, `.wav`, `.flac`, `.m4a` and `.aac` files. The
music is copied into the event file, so the event can be moved to another
computer or sent to a volunteer without losing a track. A file used by
several entries is stored once.

To hear a track:

- **Listen** plays it on the show's sound output;
- **Preview** plays it on the headphones only (the preview output);
- **Warm-up** plays it in the warm-up area (see
  [running the show](running-the-show.md#warm-up)).

### Title and trim

![Title and trim](../images/track-editor.png)

**Title and trim** shows the track's waveform. Drag the handles to where the
music should start and end, or type the times. **Trim silence** removes
silence at the start and end (a little is kept, so a soft start is never
cut), and **Whole file** puts the handles back at the ends. The headphone
buttons next to the start and end let you hear exactly where the cut is.

### Equal loudness

CueRoster measures every track's loudness (EBU R128) when it is added, and
by default plays all tracks at the same loudness. A team with a quietly
mastered recording sounds as loud as one with a loud master, and the
operator does not have to adjust the volume between teams.

## The program

![The program of a zone](../images/main.png)

Each zone has its own program: the entries in running order, with breaks
between them. On the **Program** tab:

- **Add to program** adds the selected entry. The panel "Not in any program"
  lists the entries that have no place yet. An entry can be in only one
  program in the whole event.
- **Add break** adds a break, such as lunch or the prize giving, with a
  length.
- **Move up** and **Move down** change the order.
- **Start time** sets when the zone starts and the **changeover**: the time
  between two teams.

From these, CueRoster works out a **planned time** for every line (on the
left). While the show runs, the **estimated time** under it follows what
really happens, and the panel on the right says how far ahead of or behind
schedule the zone is. The program also shows each entry's playing time and
maximum time, and marks music that is longer than allowed ("0:09 over
max").

## Speaker's text

For each entry you can write a short **speaker's text**: what the speaker
should say before the team goes on, such as "Three-time national champions,
back with a brand new show". It is printed in the
[speaker's script](sharing-and-records.md#reports).

## The check before the show

![Check before the show](../images/check.png)

**Check** (on the Home and View tabs) lists what to fix before the doors
open:

- entries with no music yet;
- music longer than the entry's maximum time;
- entries that are not in any program;
- zones with an empty program;
- music with silence at the start or end. **Trim all silence** fixes every
  track of this kind in one go.

The [sound check](running-the-show.md#sound-check) is the listening part of
the same job.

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

Something just made is selected at once, so the next button (such as **New
entry** after **Register team**) works straight away. The category offers
the categories already used, so the same one is spelt the same way every
time; a new one can still be typed. Team and club names are offered as you
type: the open event's clubs first, then names remembered from earlier
events on this computer (a team already in the event is not offered again).
Double-click a team, an entry or a track to edit it.

### Importing a list

**Import entries** reads a `.csv` or `.xlsx` list, such as the sign-up sheet,
whose first row names the columns: Team, Club, Entry, Category, Max time and
Music file (the names may be in English or Norwegian). Two more columns are
optional:

- **Start number** (or Order): the place in the running order;
- **Floor** (or Zone): the floor the entry performs on, by name ("Floor 2")
  or number ("2").

CueRoster then asks for the folder with the music files and matches them by
name; a music file may be given with or without its extension. It tells you
what it found before anything is added, and an entry that is already in the
event is not added twice.

The imported entries go straight into the programs: on the floor the list
names, or else the floor this computer plays, by start number or else in the
list's order. Afterwards CueRoster lists the entries that still have no
music.

## Music

**Add music** takes `.mp3`, `.wav`, `.flac`, `.m4a` and `.aac` files. You can
also **drag music files** from the file manager onto an entry, on the Teams
page or in the program, and an entry without music has an **Add music**
button wherever it is shown. The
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
- **Add all to program** adds every entry in that list, in the order the
  teams were entered.
- **Add break** adds a break, such as lunch or the prize giving. It asks for
  the length (15 minutes unless you change it) and goes after the selected
  line.
- **Move up** and **Move down** change the order.
- **Start time** sets when the zone starts and the **changeover**: the time
  from one team finishing to the next starting. A first plan offers 2:00.

From these, CueRoster works out a **planned time** for every line (on the
left). While the show runs, the **estimated time** under it follows what
really happens, and the panel on the right says how far ahead of or behind
schedule the zone is. That is shown only on the event's date (or, for an
event with no date, when the difference is under three hours). The program also shows each entry's playing time and
maximum time, and marks music that is longer than allowed ("0:09 over
max").

## Speaker's text

For each entry you can write a short **speaker's text**: what the speaker
should say before the team goes on, such as "Three-time national champions,
back with a brand new show". It is printed in the
[speaker's script](sharing-and-records.md#reports).

## Logo and colour

![Logo and colour](../images/event-look.png)

**Logo and colour** on the Event tab gives the printed reports the
organiser's look. **Choose logo** takes a PNG, JPEG or WebP picture (at most
10 MB); it is kept in the event file, so every computer prints it. The
colour of the band, the numbers and the headings is picked from the logo
automatically, or chosen for this event from the palette or as a code such
as `#C01020`; a light colour is darkened just enough for text to stay
readable. Without a logo, CueRoster's logo and blue are printed. The small
sheet on the left shows the result at once.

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

Each line has a button that fixes it, or goes where it can be fixed: **Add
music**, **Add to program**, **Show entry** or **Open program**.
Double-click a line to open the entry or zone it is about.

The [sound check](running-the-show.md#sound-check) is the listening part of
the same job.

# Running the show

[All features](README.md)

On the day, each computer plays one zone. Everything the operator needs is
in the right-hand panel and on the Home tab, and the most important things
have a key.

![Playing a sequence](../images/main-playing.png)

## Run the show mode

The switch at the top right of the window, or **F5**, changes from
**Prepare** to **Run the show**. The ribbon, the navigation pane and every
button that edits are hidden, so nothing can be changed by mistake. What is
left:

![Running the show](../images/show-mode.png)

- the program of the zone this computer plays, with the **next** team in
  large type on top, its planned time and length, and what plays now;
- the right-hand panel: GO, the playback buttons, sound and the favorites.

Double-clicking a line still makes it next for GO. Press **Prepare** (or
F5) to go back. Closing the event goes back to Prepare, so the next event
opens ready to set up.

## GO

The big **GO** button (or the **space bar**) starts the next cue of the
program. The button says what it will start, such as "Northern Lights Drill
– Show program · track 2 of 3". A cue is the next entry, the next track of a
sequence, or the music after a stop in a sequence. GO on a break passes the
break.

While nothing plays, the card above GO says what happens next:

- **Ready for the next team**: GO starts the next entry.
- **"Northern Lights Drill is not done"**, with an orange border: the team
  is still on the floor and GO starts its next track. This shows for an entry
  whose tracks each wait for their own GO, or after a fade out in the middle
  of a performance.
- **Nothing to play yet**: the zone's program is empty. GO is greyed out.
- **The program is done**: everything has been played. GO is greyed out;
  use Back or double-click a line to play something again.

To change what GO starts, **double-click** a line in the program, or select
it and press **Set as next** on the Program tab. Every track also has its own
play button in the program, so a single track can be played by hand at any
time.

## What plays now

The panel shows the team, the entry and the track, the time played in large
figures, the time left, and the waveform. The program marks the line that
plays. The bar under the waveform shows the time against the entry's
maximum time, so the operator can see a team that runs over.

**Click the waveform to jump** in the music, for example to go back to where
a team lost the music. Cue points and the [timecode](show-outputs.md#timecode-ltc)
follow the jump.

The **level meter** under it shows the sound that goes out, in dB.

## The playback buttons

| Button | Key | Does |
|---|---|---|
| Back | Page Up (clicker) | Moves GO one cue back, without changing what plays |
| Pause | | Pauses; while paused the button shows play and is called Resume |
| Fade out | Esc twice | Fades out what plays |
| Stop | | Stops at once |
| Skip | | Moves GO one cue forward (skips a cue), without changing what plays |

**Escape must be pressed twice** to fade out: most people press Escape to
close something, and one stray press must never fade a team's music. After
the first press the panel says "Press Esc again to fade out"; a second press
within two seconds fades out.

## The schedule

Under the GO button, CueRoster says whether the zone is **on schedule** or
how many minutes it is **ahead or behind**. The estimated times in the
program follow what really happens, so the operator and the speaker can see
when each team will go on. It is shown only on the event's date, so a
rehearsal on another day does not say the show is hours ahead or behind; an
event without a date shows it when the difference is under three hours.

## Favorites

![Favorites](../images/favorites.png)

Favorites are music played at a click, outside the program, such as break
music, a fanfare or the prize-giving music:

- **Event favorites** belong to the event, so every computer has them.
- **This computer** holds music you want at every event on this computer,
  such as your own jingle.

A click on a favorite opens its choices: **Play now**, **Rename** and
**Remove**, so a stray click never cuts into the show. The first nine also
have the keys **Ctrl+1** to **Ctrl+9**, which play at once (the menu and the
list show each favorite's key). A favorite takes over from what plays, and
GO afterwards carries on with the program where it was: the place is never
lost.

## Sound

![The sound panel](../images/sound-panel.png)

**Sound** opens the master volume and a three-band **equaliser** (bass,
middle and treble). Presets help when the hall sounds wrong: *boomy hall*,
*small speakers*, *harsh sound*, *more punch* and *flat*. The panel shows
ADJUSTED when anything differs from flat, so the next operator notices. The
sound settings belong to the computer.

## Locking the setup

![The setup is locked](../images/setup-locked.png)

**Lock setup** on the Home tab protects halls, zones, teams, entries and
music during the show, so nothing is moved or removed by accident. The
program and favorites can still be changed (a team may be late), and the
status bar says "Setup locked". Unlocking asks first, and both the locking
and the unlocking are written to the change log.

## Sound check

![Sound check](../images/sound-check.png)

**Sound check** plays the first ten seconds of every track in the zone's
program on the headphones, one after the other. Mark a track that sounds
wrong (a wrong file, silence or distortion); when you close the window,
CueRoster lists the tracks you marked so you can fix them on the Teams page.
Do this before the doors open.

## Warm-up

![Warm-up in progress](../images/warmup.png)

Many events have a warm-up area where the next teams practise to their own
music. Choose the **warm-up output** in the settings, select a team's track
on the Teams page and press **Warm-up**. The music plays in the warm-up area
while the show plays in the hall. A bar in the right-hand panel shows who is
warming up, with a button to stop, and the
[hall screen](hall-screen.md) shows it too.

## Presenter clicker

Turn on **Presenter clicker** in the settings, and a wireless presenter
(the kind used for slides) becomes a remote: **Page Down** is GO and
**Page Up** steps back. The operator can then stand by the floor.

## If the sound output is lost

If the sound output is unplugged or stops working, CueRoster stops the
music and says which output is missing. When it is plugged in again,
CueRoster takes it back by itself; nothing needs to be restarted.

## A standby computer

![Standby](../images/standby.png)

For an important zone, a second computer can stand by. Open the same event
file (or zone package) on it and press **Stand by for another computer** at
the bottom of the right-hand panel (an advanced feature: turn on **Show
advanced features** in the settings first). It follows the computer that plays the
zone over the local network, and shows what it plays and when it last
heard from it.

If the playing computer stops answering, the standby computer asks whether
to take over, and can **resume** the track from where it was, or be ready
for the next cue. The playing computer must turn on sharing on the network
in its settings, and both must be on the same network.

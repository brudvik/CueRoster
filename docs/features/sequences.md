# Sequences

[All features](README.md)

Many teams perform to several pieces of music: an entrance, the show and a
finale. A **sequence** plays them as one performance from a single GO, with
the waits, pauses, crossfades and fades the team rehearsed. It can also send
**cue points** to lighting, sound, video and the hall screen at exact
moments in the music.

![The Sequence window](../images/sequence.png)

When an entry gets its second track, CueRoster asks whether the tracks
should play straight after each other. **Yes** turns on a plain sequence (no
waits or fades), so one GO plays the whole performance; **No** leaves each
track waiting for its own GO.

Select an entry on the Teams page and press **Sequence** to open the window.
Turn on **Runs as a sequence** to use it. The program then marks the entry
with SEQUENCE.

## The timeline

All the entry's tracks are drawn on one timeline, in the order they play:

- Click the timeline to set the position, and play from there with the
  headphone button (on the preview output).
- Double-click to add a cue point, or press **Cue point here**.
- Drag a cue point's flag to move it.
- Cue points, the beat and the cue point list are advanced features: turn
  on **Show advanced features** in the settings (File) to edit them. Cue
  points already made are still drawn and still fire while hidden.
- Zoom with the slider.
- Undo and redo work inside the window. Changes are stored as you make
  them.

The heading sums it up: how many tracks, the time from GO to the end, and
how many stops wait for the operator (those are not counted in the time).

## Start and end

- **Wait after GO**: seconds of silence before the first track, so the team
  can take their places.
- **Fade in** at the start of the first track, and **fade out** at the end of
  the last one.
- **Shape of the fades**: *linear* changes the volume evenly; *equal power*
  keeps the loudness steady through a crossfade and holds a fade out full
  for longer.

## Transitions

Each track after the first has a transition from the one before:

- **Pause**: a number of seconds of silence in between (0 plays straight
  on).
- **Crossfade**: the next track fades in while the previous one fades out,
  over the seconds you choose.
- **Stop – wait for GO**: the music stops after the track, and plays on when
  the operator presses GO. The timeline marks it with "|| GO". This suits a
  part where the team speaks or poses.

## Cue points

A cue point has a name, a **kind** and a **value**:

| Kind | Value | Used for |
|---|---|---|
| General | anything | Any equipment that listens to all cue points |
| Light | the desk's cue number, such as `1` or `12.5` | A lighting desk (OSC or MIDI Show Control) |
| Sound | a cue number | QLab or a sound desk |
| Effect | a cue number | Smoke, pyro and other effects |
| Video | a cue number | A video server or QLab |
| Text | the text to show | A line on the [hall screen](hall-screen.md), such as "Welcome, Northern Lights Drill!" |

Which equipment receives which kinds is set up per receiver in the
[show outputs](show-outputs.md).

## Beats

CueRoster can find the **beat** of a track (BPM), or you can **tap** it, or
type it. With **Snap cue points to beats** on, cue points land exactly on a
beat, so the lights change in time with the music.

## Copying and templates

- **Copy from another entry** takes the wait, fades and transitions from
  another entry, track by track. Cue points and beats come along for tracks
  with the same music file.
- **Save as template** and **Use a template** keep a set-up you use often on
  this computer, such as "4 s wait, crossfades, 5 s fade out". The entry's
  own cue points are kept.

## Rehearsal

![Rehearsing a sequence](../images/sequence-rehearsal.png)

**Rehearse** plays the whole sequence on the headphones from the play
position, as the show would: the wait, the pauses, the crossfades, the fades
and the stops for GO. A playhead runs over the timeline. With **Send to
outputs** on (it is off by default, because a desk in use may react), the
cue points also go to the OSC receivers, marked as a rehearsal, so the
technicians can check their cues without the hall's speakers.
MIDI and timecode are never sent during a rehearsal, because a GO on a desk
is real.

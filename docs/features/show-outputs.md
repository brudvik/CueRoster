# Show outputs

[All features](README.md)

CueRoster can tell other equipment what happens in the show: a lighting
desk can change scene when a team starts or when a cue point is reached,
QLab can start a video, and a timecode reader can follow the music.
**Outputs** on the Home tab opens the window. The outputs belong to the
computer, are saved as you change them, and are sent only while the
computer plays a zone (a computer on standby sends nothing).

Show outputs are an advanced feature: turn on **Show advanced features** in
the settings (File) to see the Outputs button.

This page shows the window. The exact messages are listed in
[show signals](../show-signals.md), and how several computers fit together
on one network is drawn in [connections](../connections.md).

## OSC on the network

![OSC receivers](../images/outputs-osc.png)

OSC is sent over UDP straight to each receiver's address and port (never
broadcast). For each receiver you set:

- the **address**, the **UDP port** and the **prefix** (default
  `/cueroster`);
- an **own cue address**, sent when a cue point has a value. `{value}` is
  filled in, so `/cue/{value}/start` starts the QLab cue with the cue
  point's number, and `/eos/cue/1/{value}/fire` fires a cue on an ETC Eos
  desk;
- which **kinds** of cue points it takes: general, light, sound, effect,
  video and text;
- whether it also takes **the show's moments**: GO, track start, fade, end,
  pause, stop and so on.

**QLab** and **Companion** add a receiver set up for that program. **Test**
sends a test message to one receiver, so you can check the address before
the show. Every message carries the zone and the computer's name, so a desk
shared by several zones can tell them apart.

## MIDI

![MIDI receivers](../images/outputs-midi.png)

MIDI goes to a MIDI interface on Windows, Linux and macOS. A receiver sends
either **notes** (one note per kind of moment, counted from a base note, on
a channel you choose) or **MIDI Show Control**: a cue point whose value is a
cue number sends GO with that number to the desk's device id, with the
cue list if one is set. Rehearsals are never sent on MIDI.

## Timecode (LTC)

![Timecode](../images/outputs-ltc.png)

CueRoster can send SMPTE linear timecode (24, 25 or 30 frames per second)
as sound on an output of its own, for a lighting desk or a video server
that runs a programmed show against the music. It starts at 00:00:00:00 at
GO (or uses the entry's number as the hour), runs through waits and pauses,
holds at a stop and while paused, jumps when the operator jumps in the
music, and stops at the end of the entry.

## Signals sent

![Signals sent](../images/outputs-log.png)

**Signals sent** lists the latest signals, newest first, tests and
rehearsals included, so a technician can see what CueRoster sent and when.

## Safe by design

Each output has a queue and a thread of its own, so a slow or missing
lighting desk never holds up the music or the other outputs, and an error
in an output never stops the show. A cue value from an event file is only
filled into a cue address when it is a plain cue number or word, so a file
from someone else cannot start every cue in QLab.

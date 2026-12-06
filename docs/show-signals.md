# Show signals

The player raises a **show signal** at every moment other equipment might
follow, for example a lighting desk changing scene. Signals are plain values
(`ShowSignal` in `CueRoster.Application.Playback`), so an output can send them
on without knowing the event.

| Kind | When |
|---|---|
| `EntryStarted` | GO started an entry (the team is on the floor). `Duration` is the wait before its music, if any. |
| `BreakStarted` | GO passed a break. `Label` is the break's name. |
| `WaitStarted` | A sequence waits: before the first track, or in a pause between two tracks. `Duration` is the wait. |
| `TrackStarted` | A track of the program started. |
| `CuePoint` | A cue point in a sequence was reached. `Label` is its name, such as "Lights blue". |
| `FadeStarted` | A sequence's end fade or a crossfade began. `Duration` is the fade. |
| `TrackEnded` | A track reached its end point. |
| `EntryEnded` | The last track of an entry ended. |
| `Stopped` | The operator stopped the music. |
| `FavoriteStarted` | A favorite started, such as break music. |
| `HoldStarted` | A sequence stopped after a track and waits for the operator's GO; `Track` is the track GO starts. |
| `Test` | The Test button in the outputs window; it goes to one receiver only (`OnlyTarget`). |
| `Paused` | The operator paused what plays. |
| `Resumed` | The operator resumed it. |
| `Seeked` | The operator moved the play position. `Duration` is how far it jumped, negative when backwards. |

Every signal carries the zone, program line, entry and track (as GUIDs), the
team's name and the track's title, so an output can choose by any of them.
It also carries the zone's name (`ZoneName`), the computer's name
(`Machine`) and the entry's number in the program (`EntryNumber`). A cue point
adds its kind (`CueKind`: general, light, sound, effect, video, text) and its
value (`Value`), such as a desk's cue number. Signals from a rehearsal are
marked `IsRehearsal`.

How the outputs fit together, with several computers on one network, is
drawn in [connections](connections.md).

## OSC

Sent over UDP straight to each receiver's address and port (never
broadcast). The address is the receiver's prefix (default `/cueroster`)
followed by:

| Signal | Address |
|---|---|
| `EntryStarted` | `/entry/start` |
| `BreakStarted` | `/break/start` |
| `WaitStarted` | `/wait/start` |
| `TrackStarted` | `/track/start` |
| `CuePoint` | `/cue/general`, `/cue/light`, `/cue/sound`, `/cue/effect`, `/cue/video`, `/cue/text` |
| `FadeStarted` | `/fade/start` |
| `TrackEnded` | `/track/end` |
| `EntryEnded` | `/entry/end` |
| `Stopped` | `/stop` |
| `FavoriteStarted` | `/favorite/start` |
| `HoldStarted` | `/hold` |
| `Test` | `/test` |
| `Paused` | `/pause` |
| `Resumed` | `/resume` |
| `Seeked` | `/seek` |

A rehearsal's signals have `/rehearsal` in front, such as
`/cueroster/rehearsal/cue/light`. Every message has seven arguments, always
in this order: zone (string), computer (string), team (string), track title
(string), label: the cue point's or break's name (string), value (string) and
duration in seconds (float, 0 when none; for `Seeked` the jump, negative
when backwards).

A receiver can also have its own **cue address**, sent as well when a cue
point has a value: `{value}`, `{name}`, `{kind}` and `{zone}` are filled in.
For QLab, `/cue/{value}/start` starts the QLab cue with the cue point's
number. Rehearsals never send the cue address. The value is filled in only
when it is a plain cue number or word (letters, digits, `.`, `-` and `_`, at
most 32): the event file may come from someone else, and a value such as `*`
would otherwise start every cue in QLab. In `{name}` and `{zone}` every other
character becomes `_`.

## MIDI

On Windows (winmm), Linux (ALSA raw MIDI) and macOS (CoreMIDI, the
destinations by the names Audio MIDI Setup shows).

**Notes** (on the receiver's channel, velocity 127, note off right after),
counted from the receiver's base note (default 60):

| Note | Signal |
|---|---|
| base + 0 | `EntryStarted` (GO) |
| base + 1 | `TrackStarted` |
| base + 2 | `FadeStarted` |
| base + 3 | `TrackEnded` |
| base + 4 | `EntryEnded` |
| base + 5 | `Stopped` |
| base + 6 | `HoldStarted` |
| base + 7 | `WaitStarted` |
| base + 8 | `BreakStarted` |
| base + 9 | `FavoriteStarted` |
| base + 10 | `Test` |
| base + 11 | `Paused` |
| base + 12 | `Resumed` |
| base + 13 | `Seeked` |
| base + 16 + kind | `CuePoint` of a kind (general 0, light 1, sound 2, effect 3, video 4, text 5) |

A cue point whose value is a number 0–127 plays that note instead.
Rehearsals are never sent on MIDI: a MIDI message cannot be marked as one, and
a GO on a desk is real.

**MIDI Show Control**: a cue point whose value is a cue number (digits and
points, such as `12.5`) sends `GO` to the receiver's device id (127 for
all), with the cue list if one is set:
`F0 7F <device> 02 <format> 01 <cue> [00 <list>] F7`. The command format
follows the kind: light `01` (lighting), sound `10`, video `30`, effect `60`
(pyro), others `7F` (all types). Other signals are not sent in this mode.

## Timecode (LTC)

SMPTE linear timecode at 24, 25 or 30 frames per second, as sound on an
output of its own (it is a loud buzz on speakers). It starts at 00:00:00:00 at
GO (or at the entry's number as the hour, such as 03:00:00:00 for entry 3),
runs through waits and pauses as the Sequence window counts them, holds at a
stop until GO, holds while the operator pauses, jumps when the operator
moves the play position, and stops at the end of the
entry, at a break, when a favorite takes over or when the operator stops.
Rehearsals never move it. Changing other outputs leaves it running; changing
timecode's own settings restarts it where the show is.

## Adding an output

Implement `IShowSignalOutput` and register it in the service collection; the
`ShowSignalRelay` passes every signal to every output. Each output has a
queue and a thread of its own, so `Send` may block on the network or a driver
(a name lookup, a slow MIDI interface) without holding up the music or the
other outputs; signals arrive in the order they were raised, and their `At`
says when that was. An exception from an output is swallowed, so a failing
lighting desk never stops the music.

The latest 100 signals can also be read with the `GetRecentSignals` query.

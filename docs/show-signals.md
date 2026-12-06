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

Every signal carries the zone, program line, entry and track (as GUIDs), the
team's name and the track's title, so an output can choose by any of them.

## Adding an output

Implement `IShowSignalOutput` and register it in the service collection; the
`ShowSignalRelay` passes every signal to every output. `Send` runs on the
thread that raised the signal (often the playback timer): return quickly, and
do slow work (network, serial ports) on a queue of your own. An exception from
an output is swallowed, so a failing lighting desk never stops the music.

The latest 100 signals can also be read with the `GetRecentSignals` query.

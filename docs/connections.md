# Connections

How CueRoster talks to the equipment around it: lighting desks, sound
mixers, show control software, video and the hall screens. What goes out is
described in [show signals](show-signals.md); this page shows how it fits
together.

## One computer, many systems

The computer that plays a zone sends a **show signal** at every moment of the
show (GO, track start, a cue point, a fade, a stop). The show outputs window
(Home tab, **Outputs**) decides where each signal goes. Every receiver
chooses which kinds of cue points it takes, so the lighting desk gets the
light cues and QLab the sound cues.

```mermaid
flowchart LR
    subgraph CR["CueRoster (the computer playing Hall A)"]
        P["Player<br/>GO · sequence · cue points"]
        R["Show outputs<br/>(set up per computer)"]
        P -->|show signals| R
    end

    R -->|"OSC /hall-a/cue/light<br/>Light cue points"| L["Lighting desk<br/>(ETC Eos, grandMA, …)"]
    R -->|"OSC /cue/12/start<br/>Sound cue points"| Q["QLab"]
    R -->|"OSC /hall-a/cue/video<br/>Video cue points"| C["Bitfocus Companion<br/>→ video, cameras, streaming"]
    R -->|"MIDI Show Control<br/>GO cue 12.5"| M["Lighting desk over MIDI"]
    R -->|"MIDI notes"| N["Anything with MIDI in"]
    R -->|"LTC timecode<br/>on its own sound output"| T["Desk running a<br/>timecode cue list"]
    P -->|"music"| PA["Hall speakers"]
    P -->|"live status on the LAN<br/>(text cue points too)"| H["Hall screens"]
```

| Output | Carries | Typical receiver |
|---|---|---|
| OSC (UDP, unicast) | Every signal as an address and seven arguments; optionally the receiver's own cue address, such as `/cue/{value}/start` | Lighting desks, QLab, Companion, mixers with OSC |
| MIDI notes | A note per moment and per cue point kind; a cue point with a number 0–127 plays that note | Desks, samplers, anything with MIDI in |
| MIDI Show Control | `GO` with the cue point's cue number, to the equipment of its kind (lighting, sound, video, pyro) | Theatre lighting desks |
| LTC | SMPTE timecode as sound: 0 at GO, held at a stop | Desks running a cue list on time |
| Hall screens | Who is on the floor, the track, and text cue points | Screens on other computers on the LAN |

## Which cue goes where

A cue point has a **kind** and a **value**. The kind picks the receivers; the
value tells the receiver what to do (a cue number, a note, a text).

```mermaid
flowchart LR
    subgraph Seq["Sequence of an entry"]
        C1["0:05 Light · 12"]
        C2["0:35 Sound · 4"]
        C3["1:10 Video · intro"]
        C4["2:20 Text · Welcome, Fjordbyen!"]
        C5["2:48 Effect · 7"]
    end

    C1 --> Desk["Lighting desk<br/>(takes Light)"]
    C2 --> QLab["QLab<br/>(takes Sound)"]
    C3 --> Comp["Companion<br/>(takes Video)"]
    C4 --> Screen["Hall screen<br/>(shows Text)"]
    C5 --> Desk
    C5 --> Pyro["MSC pyro<br/>(takes Effect)"]
```

A receiver with no kinds ticked takes every kind. A receiver that also takes
"the show's moments" gets GO, track starts, fades and stops as well.

## Several computers on one network

At a big event each hall has its own CueRoster computer, often with its own
desk and mixer. Outputs are therefore set up **per computer**, not in the
event file:

- Each computer sends straight to its own receivers' addresses (unicast),
  never broadcast, so it cannot reach another hall's desk by accident.
- Every OSC message carries the zone and the computer's name, and each
  receiver can have its own address prefix (such as `/hall-a`), so one desk
  shared by two halls can tell them apart.
- Only a computer that plays a zone sends. A computer on standby, ready to
  take over another, sends nothing until it takes over.

```mermaid
flowchart TB
    subgraph A["Hall A"]
        CA["CueRoster A<br/>plays Hall A"]
        DA["Lighting desk A"]
        QA["QLab A"]
    end
    subgraph B["Hall B"]
        CB["CueRoster B<br/>plays Hall B"]
        MB["Mixer B"]
    end
    S["CueRoster standby<br/>(follows A, sends nothing)"]
    SCR["Hall screens"]

    CA -->|"OSC /hall-a/…"| DA
    CA -->|"OSC /cue/…/start"| QA
    CB -->|"OSC /hall-b/…"| MB
    CA -. "live status" .-> S
    CA -. "live status" .-> SCR
    CB -. "live status" .-> SCR
```

If the standby computer takes over Hall A, it sends to the receivers set up
on itself: set them up the same as on CueRoster A before the event.

## Checking before the show

- **Test** beside each receiver sends a test signal to that receiver only,
  even when it is switched off, and the window lists every signal sent.
- **Rehearse** in the Sequence window plays the whole run on the headphones.
  With *Send to outputs* ticked, its signals also reach the OSC receivers,
  under `/rehearsal/…`, so a technician can check the cues without the
  hall's speakers. They never go to MIDI or timecode, which cannot mark them
  as a rehearsal.

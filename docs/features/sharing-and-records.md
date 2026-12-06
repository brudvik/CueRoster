# Sharing and records

[All features](README.md)

## Saving and sharing the event

An event is one `.cueroster` file with all its music inside. **Save** (Ctrl+S)
and **Save as** work as in any program, and the status bar says whether all
changes are saved. Send the file to a volunteer, and they have everything:
the halls, the teams, the music and the programs.

### Zone packages

For a big event, a volunteer often needs only their own zone. **Save zone
package** on the Event tab (or the File page) asks which zone, and saves a
smaller file with that zone's program, its entries and their music. It
opens like any event.

## The change log

![The change log](../images/change-log.png)

Every change to the event is logged: what changed, who made it (the
operator's name), on which computer, in which zone and when. The log is kept
in the event file, so the organiser can see afterwards what happened on the
day, such as a team moved in the program or a track replaced. Open it with
**Change log** on the View tab. **Export change log** saves it as a PDF,
or as CSV for a spreadsheet.

## Undo and redo

**Undo** (Ctrl+Z) and **Redo** (Ctrl+Y) work for every change to the
event. An undo is itself written to the change log, naming what was undone,
so the record stays complete.

## Recovery after a crash

CueRoster keeps a recovery copy of unsaved changes. If the computer or
the program stops without closing properly, CueRoster offers to recover the
event when it starts again, as it was, standing on the same program line, so
the show can go on from where it was.

## Reports

From the **Program** tab (or the File page), for the zone shown:

**Print program**: the zone's program as a PDF, with each team's entry,
category, playing time and maximum time. An entry whose music is too long is
marked in red.

![Printed program](../images/report-program.png)

**Speaker's script**: the program as a PDF for the speaker, with the planned
time, the club, the [speaker's text](setting-up.md#speakers-text) and the
music under every team, and the breaks in between.

![Speaker's script](../images/report-speaker-script.png)

**Time report**: how long every entry's music actually played, against its
maximum time, as a PDF or CSV. The times come from the change log, so they
show what really happened.

![Time report](../images/report-time-report.png)

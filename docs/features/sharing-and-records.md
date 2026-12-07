# Sharing and records

[All features](README.md)

## Saving and sharing the event

An event is one `.cueroster` file with all its music inside. **Save** (Ctrl+S)
and **Save as** work as in any program, and the status bar says whether all
changes are saved and how large the file is (it holds the music, so it
can be hundreds of megabytes: check that it fits on the memory stick). Send the file to a volunteer, and they have everything:
the halls, the teams, the music and the programs.

### Zone packages

For a big event, a volunteer often needs only their own zone. **Save zone
package** on the Event tab (or the File page) asks which zone, and saves a
smaller file with that zone's program, its entries and their music. It
opens like any event.

### Bringing a zone package back

After the show, the volunteer sends the package back (saved, with
everything that was played). **Bring back zone package** on the Event tab
(or the File page) adds that floor's change log to the organiser's event:
only the lines it does not have yet, in time order. The time report then
covers every floor. The package's program is not copied, so a change made
on a floor computer shows in the log but never overwrites the organiser's
plan. A package from another event is refused.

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

From the **Program** tab (or the File page), for the zone shown. Every PDF
has the organiser's [logo and colour](setting-up.md#logo-and-colour) (or
CueRoster's), the event, the day and the hall at the top, a summary in
tiles, and "Page 1 of 3" at the bottom; a long table repeats its header on
every page.

**Program for audience** and **Program for judges**: the zone's program as a
PDF, with the planned time, the team and its club, the entry, the category
and the music's length, and the breaks with their times. The judges'
version adds the maximum time and marks music that is too long.

![Printed program](../images/report-program.png)

**Speaker's script**: the program as a PDF for the speaker, in large type,
with the planned time and start number, the category and club, the
[speaker's text](setting-up.md#speakers-text), the music and a box to tick
when the team is announced. A break says who comes next, and the foot of
each page says what follows on the next.

![Speaker's script](../images/report-speaker-script.png)

**Time report**: how long every entry's music actually played, against its
maximum time, as a PDF or CSV, with how many entries were played, how many
went over, the first start and the last stop, and lines for the sound
operator's and the head judge's signatures. The times come from the change
log, so they show what really happened.

![Time report](../images/report-time-report.png)

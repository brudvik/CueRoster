<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="assets/png/cueroster-logo-dark-1200.png">
    <img src="assets/png/cueroster-logo-light-1200.png" alt="CueRoster" width="480">
  </picture>
</p>

<p align="center">
  <a href="https://github.com/brudvik/CueRoster/actions/workflows/ci.yml"><img src="https://github.com/brudvik/CueRoster/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
  <a href="https://github.com/brudvik/CueRoster/releases/latest"><img src="https://img.shields.io/github/v/release/brudvik/CueRoster?sort=semver" alt="Latest release"></a>
  <a href="LICENSE"><img src="https://img.shields.io/github/license/brudvik/CueRoster" alt="MIT licence"></a>
  <img src="https://img.shields.io/badge/.NET-10-512BD4" alt=".NET 10">
  <img src="https://img.shields.io/badge/platforms-Windows%20%7C%20Linux%20%7C%20macOS-informational" alt="Windows, Linux and macOS">
  <img src="https://img.shields.io/badge/languages-English%20%7C%20Norsk-informational" alt="English and Norwegian">
</p>

<p align="center"><a href="https://www.brudvik.org/prosjekter/cueroster?utm_source=github.com">Project page on brudvik.org</a> · <a href="https://www.brudvik.org/artikler/musikken-pa-drillstevnet-cueroster?utm_source=github.com">Article (in Norwegian): why I made CueRoster</a></p>

# CueRoster

**Organise and play competition music: from registration to the last cue.**

CueRoster is a free, open-source desktop application for events where teams
perform to music. It was born from Norwegian drill, but fits dance,
cheerleading, rhythmic gymnastics, figure skating and similar sports.

![CueRoster playing a show](docs/images/main-playing.png)

- An **event** has halls, each split into **zones**; one PC runs one zone.
  A new event asks for its name, date, hall and floors (or starts from last
  year's event), and then shows the first steps until the show is ready. A
  **demo event** with generated music lets you try everything first.
- **Teams** register **entries**, each with one or more music **tracks** and
  an optional maximum time. Import them from a spreadsheet, with start
  numbers and floors, or drag the music onto an entry.
- The organiser sets up the whole event and shares it with volunteers, as the
  whole event or as a package for one zone, whose change log comes back
  after the show.
- During the show the operator plays the **program** with one key (GO), can
  go back, start any single track, and switch to **favorites** such as break
  music without losing the place. **Run the show** hides everything that
  edits and shows the next team in large type.
- **Sequences** play several tracks as one performance, with waits,
  crossfades, fades and cue points for lighting, sound and video.
- A **hall screen** shows who is on the floor, who is next and who should
  get ready. Turn on the advanced features for **show outputs** (OSC, MIDI,
  timecode) that drive lighting desks, QLab and video.
- Every change made on the day is logged, and can be undone.
- Printed **programs** (for the audience and the judges), a **speaker's
  script** and a **time report** with signature lines, as PDFs with the
  organiser's logo and colour.

The interface feels like Microsoft Word, so first-time volunteers find their
way. English and Norwegian, light and dark mode, on Windows, Linux and macOS.

**[See every feature, with screenshots →](docs/features/README.md)**

<table>
  <tr>
    <td><a href="docs/features/running-the-show.md#run-the-show-mode"><img src="docs/images/show-mode.png" alt="Run the show"></a></td>
    <td><a href="docs/features/getting-started.md#the-welcome-page"><img src="docs/images/getting-started.png" alt="The first steps of a new event"></a></td>
  </tr>
  <tr>
    <td align="center"><a href="docs/features/running-the-show.md#run-the-show-mode">Run the show</a></td>
    <td align="center"><a href="docs/features/getting-started.md#the-welcome-page">From empty event to show</a></td>
  </tr>
  <tr>
    <td><a href="docs/features/sharing-and-records.md#reports"><img src="docs/images/report-program.png" alt="Printed program for the judges"></a></td>
    <td><a href="docs/features/sharing-and-records.md#reports"><img src="docs/images/report-speaker-script.png" alt="Speaker's script"></a></td>
  </tr>
  <tr>
    <td align="center"><a href="docs/features/sharing-and-records.md#reports">Programs with your logo</a></td>
    <td align="center"><a href="docs/features/sharing-and-records.md#reports">The speaker's script</a></td>
  </tr>
  <tr>
    <td><a href="docs/features/sequences.md"><img src="docs/images/sequence.png" alt="Sequence window"></a></td>
    <td><a href="docs/features/hall-screen.md"><img src="docs/images/hall-active.png" alt="Hall screen"></a></td>
  </tr>
  <tr>
    <td align="center"><a href="docs/features/sequences.md">Sequences with cue points</a></td>
    <td align="center"><a href="docs/features/hall-screen.md">The hall screen</a></td>
  </tr>
</table>

> **Status:** version 0.3. The show can be set up and run from start to
> finish; 0.3 brings printed reports with the organiser's logo, a demo
> event, events started from last year's and names offered as you type; see
> the [changelog](CHANGELOG.md) and the
> [concept](docs/konsept/index.html) (Norwegian). Feedback and bug reports
> are welcome in the [issues](https://github.com/brudvik/CueRoster/issues).

## Install

Download the installer for your system from the
[releases](https://github.com/brudvik/CueRoster/releases):
`CueRoster-win-Setup.exe` (Windows), `CueRosterApp.AppImage` (Linux) or
`CueRoster-osx-Setup.pkg` (macOS; `-osx-x64-` for Intel). CueRoster then keeps
itself up to date. The packages are not signed yet, so Windows and macOS warn
the first time; see [releasing](docs/releasing.md#signing).

## Build

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download) and a C
compiler for the native audio library (Visual Studio Build Tools with C++ on
Windows, `cc` on Linux and macOS). Build the native library once:

```sh
./native/build.ps1     # Windows (PowerShell)
sh native/build.sh     # Linux and macOS
```

Then:

```sh
dotnet build CueRoster.slnx
dotnet test CueRoster.slnx
dotnet run --project src/CueRoster.Desktop
```

Options: `--lang en|nb` and `--theme system|light|dark`.

## Documentation

- [Features, with screenshots](docs/features/README.md): getting started,
  setting up an event, sequences, running the show, the hall screen, show
  outputs, and sharing and records
- [Architecture](docs/architecture.md)
- [Connections: lighting, sound, video and hall screens](docs/connections.md)
- [Show signals: OSC, MIDI and timecode](docs/show-signals.md)
- [Installers, releases and updates](docs/releasing.md)
- [Contributing](CONTRIBUTING.md)
- [Changelog](CHANGELOG.md)
- [Third-party notices](THIRD-PARTY-NOTICES.md)

## Licence

[MIT](LICENSE) © 2026 Kjell Arne Brudvik – [github.com/brudvik](https://github.com/brudvik)

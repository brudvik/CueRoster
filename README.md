<p align="center">
  <img src="assets/png/cueroster-logo-light-1200.png" alt="CueRoster" width="480">
</p>

# CueRoster

**Organise and play competition music: from registration to the last cue.**

CueRoster is a free, open-source desktop application for events where teams
perform to music. It was born from Norwegian drill, but fits dance,
cheerleading, rhythmic gymnastics, figure skating and similar sports.

- An **event** has halls, each split into **zones**; one PC runs one zone.
- **Teams** register **entries**, each with one or more music **tracks** and
  an optional maximum time.
- The organiser sets up the whole event and shares it with volunteers, as the
  whole event or as a package for one zone.
- During the show the operator plays the **program** with one key (GO), can
  go back, start any single track, and switch to **favorites** such as break
  music without losing the place.
- Every change made on the day is logged.

The interface feels like Microsoft Word, so first-time volunteers find their
way. English and Norwegian, light and dark mode, on Windows, Linux and macOS.

> **Status:** early development (0.1 in progress): the show can be set up
> and run, music is played with GO, and every change is logged. See the
> [concept](docs/konsept/index.html) (Norwegian) and the
> [changelog](CHANGELOG.md).

## Install

Download the installer for your system from the
[releases](https://github.com/brudvik/CueRoster/releases):
`CueRoster-win-Setup.exe` (Windows), `CueRoster-linux.AppImage` (Linux) or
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

- [Architecture](docs/architecture.md)
- [Connections: lighting, sound, video and hall screens](docs/connections.md)
- [Show signals: OSC, MIDI and timecode](docs/show-signals.md)
- [Installers, releases and updates](docs/releasing.md)
- [Contributing](CONTRIBUTING.md)
- [Changelog](CHANGELOG.md)
- [Third-party notices](THIRD-PARTY-NOTICES.md)

## Licence

[MIT](LICENSE) © 2026 Kjell Arne Brudvik – [github.com/brudvik](https://github.com/brudvik)

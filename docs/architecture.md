# Architecture

This document describes how CueRoster's code is organised and why. It is kept
up to date as the code changes.

## Goals that shape the design

1. **Playback never fails during a show.** Audio runs on its own thread,
   preloads the next track and is unaffected by a busy UI.
2. **Every change is explicit and logged.** Volunteers may change the run
   order on the day, and organisers must be able to answer for it afterwards.
3. **Runs the same on Windows, Linux and macOS.**
4. **Approachable for contributors.** Small files, documented code, few
   dependencies, all of them with permissive licences.

## Layers

```
CueRoster.Desktop          Avalonia UI, ribbon, themes, localisation
   │                       (composition root: wires everything together)
   ├── CueRoster.Infrastructure   SQLite in .cueroster files, import, storage
   ├── CueRoster.Audio            playback engine and audio devices
   │          │
   └──────────┴── CueRoster.Application   commands, queries, ports
                         │
                  CueRoster.Domain        model and rules, no dependencies
```

Dependencies point inwards only. `Domain` references nothing,
`Application` only `Domain`. `Infrastructure` and `Audio` implement interfaces
(ports) declared in `Application` and do not know each other. These rules are
checked by `tests/CueRoster.Architecture.Tests/LayerDependencyTests.cs`.

## CQRS

- A **command** changes state and returns a result:
  `ICommand<TResult>`, handled by exactly one `ICommandHandler<TCommand, TResult>`.
- A **query** reads state and changes nothing:
  `IQuery<TResult>`, handled by one `IQueryHandler<TQuery, TResult>`.
- The UI only talks to `IDispatcher` (`SendAsync` / `QueryAsync`).

Because every change passes through a command handler, the change log, undo
and redo are added in one place rather than in every view.

The dispatcher is our own (`Application/Messaging/Dispatcher.cs`). MediatR is
no longer free for commercial use, and the dispatcher is about a hundred
lines, so owning it avoids a licence dependency. For each concrete request
type a typed invoker is built once with reflection and cached; later calls are
a dictionary lookup and a normal method call.

Handlers are registered by scanning an assembly
(`services.AddHandlersFrom(assembly)`); `AddCueRosterApplication()` scans the
Application assembly.

## Domain vocabulary (planned for 0.1)

| Term     | Meaning                                                    |
|----------|------------------------------------------------------------|
| Event    | A competition. Stored as one `.cueroster` document.        |
| Hall     | A building or arena.                                       |
| Zone     | A part of a hall. One PC runs one zone.                    |
| Team     | A squad, team or individual performer.                     |
| Entry    | One performance, optionally with a maximum time.           |
| Track    | One music file in an entry; an entry has one or more.      |
| Program  | The ordered run order of one zone.                         |
| Favorite | A track always ready (break music); per event or per PC.   |

## Desktop

- **Theme:** `Fluent2Theme` plus `Themes/BrandResources.axaml`, which defines
  every brand colour for both `Light` and `Dark`. The app follows the OS
  setting by default.
- **Localisation:** `Localization/Strings.resx` (English, neutral) and
  `Strings.nb.resx` (Norwegian Bokmål), read by `Localizer` and used in XAML
  through `LocalizeExtension`. A test checks both files have the same keys.
- **Start-up options:** `--lang en|nb` and `--theme system|light|dark`, so
  both languages and modes can be checked without changing OS settings.

## Enforced rules

| Rule                                   | Enforced by                         |
|----------------------------------------|-------------------------------------|
| Public API has XML docs                | Build (CS1591 as error)             |
| No analyzer warnings                   | Build (`TreatWarningsAsErrors`)     |
| Layers only reference inwards          | `LayerDependencyTests`              |
| No code file over 300 lines            | `FileSizeTests`                     |
| English and Norwegian text complete    | `LocalizationTests`                 |

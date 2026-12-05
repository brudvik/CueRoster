# CueRoster – guidance for Claude Code

CueRoster is an open-source (MIT) desktop app for organising and playing
competition music, born from Norwegian drill. See `README.md` for the domain
and `docs/architecture.md` for how the code is organised. The approved concept
is in `docs/konsept/index.html` (Norwegian).

The project owner writes in Norwegian; answer in Norwegian. Code is English.

## Rules (non-negotiable)

- **English code.** Identifiers, comments, XML docs, commit messages and
  file names are English.
- **Bilingual UI.** Every visible string lives in `Localization/Strings.resx`
  (English) and `Localization/Strings.nb.resx` (Norwegian Bokmål), used in
  XAML as `{loc:Localize Key}` and in code as `Localizer.Get("Key")`. Add both
  translations in the same change. A test fails if the keys differ.
- **Light and dark.** Colours come from `Themes/BrandResources.axaml` via
  `{DynamicResource ...}`, defined for both `Light` and `Dark`. Never hard-code
  a colour in a view.
- **Thorough documentation.** XML doc comments on every public type and member
  (missing docs fail the build), comments explaining *why* on non-obvious
  logic, and a short header comment in every XAML file.
- **Max 300 lines per code file** (`.cs`, `.axaml`). Split before reaching it:
  smaller types, partial classes, one handler per file. A test enforces it.
- **Changelog.** Update `CHANGELOG.md` (Keep a Changelog, under
  `[Unreleased]`) in the same commit as the change.
- **Native code** (`native/cueroster_audio.c`) follows the same rules: English,
  commented, under 300 lines. `native/miniaudio/` is third-party and unmodified.
- **Warnings are errors.** Fix analyzer warnings; suppress only with a
  comment explaining why.

## Architecture in one breath

Dependencies point inwards: `Domain` ← `Application` ← `Infrastructure` /
`Audio` ← `Desktop` (composition root). All state changes go through commands
(`ICommand<T>` + `ICommandHandler`), reads through queries. The UI talks only
to `IDispatcher`. No MediatR or other third-party mediator: we own the
dispatcher. No third-party UI control libraries: the ribbon is our own.

## Commands

```sh
./native/build.ps1          # once: native audio library (Windows; build.sh elsewhere)
dotnet build CueRoster.slnx
dotnet test CueRoster.slnx
dotnet run --project src/CueRoster.Desktop -- --lang nb --theme dark
```

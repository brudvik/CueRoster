# Contributing to CueRoster

Thank you for helping! CueRoster is run by volunteers for volunteers, so
clarity matters more than cleverness.

## Getting started

1. Install the [.NET 10 SDK](https://dotnet.microsoft.com/download) and a C
   compiler: Visual Studio Build Tools with "Desktop development with C++" on
   Windows, or `cc` (gcc/clang) on Linux and macOS.
2. Build the native audio library (once, and after changing `native/`):

   ```sh
   ./native/build.ps1     # Windows (PowerShell)
   sh native/build.sh     # Linux and macOS
   ```

3. Build and test:

   ```sh
   dotnet build CueRoster.slnx
   dotnet test CueRoster.slnx
   ```

4. Run the app, optionally in another language or mode:

   ```sh
   dotnet run --project src/CueRoster.Desktop -- --lang nb --theme dark
   ```

## Rules

- **Code is in English**: names, comments, documentation and commit messages.
- **The UI is in English and Norwegian.** Put every visible string in
  `Strings.resx` and `Strings.nb.resx`, never in code or XAML.
- **Light and dark mode.** Use the brand resources in
  `Themes/BrandResources.axaml`; never hard-code colours.
- **Document everything.** Public types and members need XML doc comments (the
  build fails without them). Explain *why* in comments where the code is not
  obvious.
- **No file over 300 lines.** Split large files; a test enforces this.
- **Update `CHANGELOG.md`** under `[Unreleased]` following
  [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).
- **Tests** for domain rules and command handlers.

See [docs/architecture.md](docs/architecture.md) for how the code is organised.

# Changelog

All notable changes to CueRoster are documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Added

- Solution skeleton for .NET 10 with the layers `CueRoster.Domain`,
  `CueRoster.Application`, `CueRoster.Infrastructure`, `CueRoster.Audio` and
  `CueRoster.Desktop` (Avalonia UI 12), plus test projects.
- CQRS foundation in Application: command and query contracts, a dispatcher
  without third-party mediator libraries, and handler registration by
  assembly scanning.
- Desktop shell laid out like Microsoft Word: tab strip, ribbon area,
  navigation pane, page on a desk and status bar.
- English and Norwegian (Bokmål) UI text from resource files, chosen from the
  operating system or with `--lang en|nb`.
- Light and dark mode from brand theme resources, following the operating
  system or set with `--theme system|light|dark`.
- Architecture tests that enforce the layer rules, the 300-line limit per code
  file and identical keys in the English and Norwegian resource files.
- Build settings shared by all projects: warnings as errors, required XML
  documentation, central package management and nuget.org as the only source.
- Continuous integration on Windows, Linux and macOS.
- Project documents: README, LICENSE (MIT), CONTRIBUTING, architecture notes
  and the concept page in `docs/konsept/`.
- Logo assets for light and dark backgrounds in SVG, PNG, ICO and WebP.

[Unreleased]: https://github.com/brudvik/CueRoster/commits/main

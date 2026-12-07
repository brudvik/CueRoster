# Third-party notices

CueRoster includes or uses the following third-party software.

## miniaudio 0.11.26

- Source: <https://github.com/mackron/miniaudio> (tag `0.11.26`)
- Location: `native/miniaudio/miniaudio.h`, unmodified
- Licence: public domain (Unlicense) or MIT No Attribution, at your choice;
  see `native/miniaudio/LICENSE`
- Used for: audio decoding and playback on Windows, Linux and macOS, through
  the wrapper in `native/cueroster_audio.c`

## Fluent UI System Icons

- Source: <https://github.com/microsoft/fluentui-system-icons>
- Location: path data copied into `src/CueRoster.Desktop/Themes/Icons.axaml`
  (each icon names its source)
- Licence: MIT, Copyright (c) 2020 Microsoft Corporation
- Used for: the icons in the ribbon, lists and dialogs

## Inter

- Source: <https://github.com/rsms/inter> (release 4.1)
- Location: `src/CueRoster.Infrastructure/Reports/Fonts/`, cut down to Latin
  letters and punctuation (see the `README.md` there)
- Licence: SIL Open Font License 1.1, Copyright (c) 2016 The Inter Project
  Authors; see `src/CueRoster.Infrastructure/Reports/Fonts/OFL.txt`
- Used for: the text of the printed reports (PDF)

## NuGet packages

Avalonia (MIT), Microsoft.Extensions.DependencyInjection (MIT), SkiaSharp
(MIT, drawing the PDF reports and reading logos;
<https://github.com/mono/SkiaSharp>), Velopack
(MIT, installing and updating; <https://github.com/velopack/velopack>) and the test
packages listed in `Directory.Packages.props`, each under its own licence as
published on nuget.org.

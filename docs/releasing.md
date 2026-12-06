# Installers, releases and updates

CueRoster is installed and updated with [Velopack](https://velopack.io)
(MIT). The packer, `vpk`, is pinned in `.config/dotnet-tools.json`. It must
have the same version as the `Velopack` package in `Directory.Packages.props`.

## Making a release

1. Turn `[Unreleased]` in `CHANGELOG.md` into `## [0.2.0] - <date>`.
2. Set `<Version>` in `Directory.Build.props` and commit.
3. Tag and push: `git tag v0.2.0 && git push origin v0.2.0`.

`.github/workflows/release.yml` runs on the tag. On Windows, Linux and macOS
it builds the native audio library, runs the tests, publishes CueRoster
self-contained (no .NET needed) and packs it with `vpk`. It then creates the
GitHub release, with the changelog section as the release notes.

A version with a pre-release part (`0.2.0-beta.1`) becomes a pre-release.
Installed test versions update to pre-releases and releases; installed release
versions update to releases only.

| File | What it is |
|---|---|
| `CueRoster-win-Setup.exe` | Installs for the current user, without administrator rights, to `%LOCALAPPDATA%\CueRosterApp`, with shortcuts and an entry under Settings → Apps |
| `CueRoster-win-Portable.zip` | The same, to unpack and run from any folder |
| `CueRoster-linux.AppImage` | Runs on most Linux distributions (mark it executable) |
| `CueRoster-osx-Setup.pkg`, `CueRoster-osx-x64-Setup.pkg` | macOS, Apple Silicon and Intel |
| `CueRosterApp-<version>-…-full.nupkg`, `releases.<channel>.json` | What installed copies read and download to update |

The Velopack id is `CueRosterApp`, not `CueRoster`. Uninstalling deletes the
install folder, and `%LOCALAPPDATA%\CueRoster` holds the music library, the
settings and the recovery points. Those are kept.

To pack on Windows locally, build the native library first. Then run
`dotnet tool restore`, then `dotnet publish src/CueRoster.Desktop -c Release -r win-x64 --self-contained -o publish`,
then `dotnet vpk pack -u CueRosterApp -v 0.2.0 -p publish -e CueRoster.exe --runtime win-x64 -o releases`.

## Updates

`VelopackUpdater` handles updates.

- **When it looks:** an installed CueRoster looks a minute after start and
  then once a day. Settings → "Look for new versions by itself" turns this
  off. "Check for updates" looks at once.
- **What it downloads:** a new version is downloaded in the background and
  checked against the SHA-256 in `releases.<channel>.json`.
- **When it switches:** the new version is used from the next start.
  CueRoster never restarts by itself, because music must not stop in the
  middle of a show. The status bar offers "Version x is ready – restart",
  which asks first and saves the usual way.
- **What is sent:** nothing about the user, the computer or the event.

A copy run from a build folder (development) does not update. To try an
update before publishing it:

1. Install the older version.
2. Pack the newer one into a folder.
3. Start the installed CueRoster with `CUEROSTER_UPDATE_SOURCE` set to that
   folder.

## Signing

The packages are not signed. Windows SmartScreen shows "Windows protected
your PC" the first time; choose More info → Run anyway. macOS Gatekeeper
refuses an unsigned package; right-click → Open, or allow it under System
Settings → Privacy & Security.

Signing removes the warnings, but costs money:

- **Windows:** a code-signing certificate, about 100–400 USD a year, or
  Azure Trusted Signing at about 10 USD a month. Pass it to `vpk pack` with
  `--signParams` or `--azureTrustedSignFile`.
- **macOS:** an Apple Developer membership (99 USD a year) for signing and
  notarisation, with `--signAppIdentity`, `--signInstallIdentity` and
  `--notaryProfile`.

It is the project owner's decision.

<#
.SYNOPSIS
    Builds the native audio library (cueroster_audio.dll) for Windows.

.DESCRIPTION
    Compiles native/cueroster_audio.c (which includes miniaudio) and
    native/cueroster_osdecode.c (AAC through the OS) and
    native/cueroster_loudness.c (loudness measurement), native/cueroster_master.c
    (equaliser, volume, meters), native/cueroster_waveform.c and
    native/cueroster_ltc.c (timecode) with the
    Microsoft C compiler and places the result where the CueRoster.Audio
    project picks it up: src/CueRoster.Audio/runtimes/win-<arch>/native/.

    Requires Visual Studio or the Build Tools with the "Desktop development
    with C++" workload. The compiler is located with vswhere, so no
    developer command prompt is needed.

.PARAMETER Arch
    x64 (default) or arm64.
#>
param(
    [ValidateSet('x64', 'arm64')]
    [string]$Arch = 'x64'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$sources = (Join-Path $PSScriptRoot 'cueroster_audio.c'), (Join-Path $PSScriptRoot 'cueroster_osdecode.c'),
    (Join-Path $PSScriptRoot 'cueroster_loudness.c'), (Join-Path $PSScriptRoot 'cueroster_master.c'),
    (Join-Path $PSScriptRoot 'cueroster_waveform.c'), (Join-Path $PSScriptRoot 'cueroster_ltc.c')
$sourceArgs = ($sources | ForEach-Object { "`"$_`"" }) -join ' '
$outDir = Join-Path $root "src/CueRoster.Audio/runtimes/win-$Arch/native"
New-Item -ItemType Directory -Force $outDir | Out-Null

$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
if (-not (Test-Path $vswhere)) { throw 'vswhere.exe not found. Install Visual Studio Build Tools with C++.' }
$vs = & $vswhere -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (-not $vs) { throw 'No Visual Studio installation with the C++ tools was found.' }

$vcvars = Join-Path $vs 'VC\Auxiliary\Build\vcvarsall.bat'
$hostArch = if ($Arch -eq 'arm64') { 'x64_arm64' } else { 'x64' }
$objDir = Join-Path ([IO.Path]::GetTempPath()) "cueroster-native-$Arch"
New-Item -ItemType Directory -Force $objDir | Out-Null

# vcvarsall.bat itself looks for vswhere on PATH.
$env:PATH = "$(Split-Path -Parent $vswhere);$env:PATH"

# /O2 optimise, /MT static runtime (no VC++ redistributable needed), /LD build a DLL.
$compile = "cl /nologo /O2 /MT /W3 /LD $sourceArgs /Fo`"$objDir\\`" /Fe`"$outDir\cueroster_audio.dll`" /link /NOIMPLIB /NOEXP"

# Windows PowerShell treats anything on a native tool's stderr as an error;
# the compiler's exit code is what decides success here.
$ErrorActionPreference = 'Continue'
cmd /c "`"$vcvars`" $hostArch >nul 2>&1 && $compile 2>&1"
$exitCode = $LASTEXITCODE
$ErrorActionPreference = 'Stop'
if ($exitCode -ne 0) { throw "Native build failed with exit code $exitCode." }

Write-Host "Built $outDir\cueroster_audio.dll"

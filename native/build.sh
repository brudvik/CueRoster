#!/usr/bin/env sh
# Builds the native audio library for Linux or macOS.
#
# Compiles native/cueroster_audio.c (which includes miniaudio) and
# native/cueroster_osdecode.c (AAC through the OS) and
# native/cueroster_loudness.c (loudness measurement), native/cueroster_master.c
# (equaliser, volume, meters), native/cueroster_waveform.c and
# native/cueroster_ltc.c (timecode), and places the
# result where the CueRoster.Audio project picks it up:
#   Linux:  src/CueRoster.Audio/runtimes/linux-<arch>/native/libcueroster_audio.so
#   macOS:  src/CueRoster.Audio/runtimes/osx/native/libcueroster_audio.dylib
#           (one universal file for Apple Silicon and Intel)
#
# Requires a C compiler (cc/gcc/clang). On Linux, the ALSA or PulseAudio
# libraries are loaded at run time by miniaudio; no -dev packages are needed.
set -eu

here="$(cd "$(dirname "$0")" && pwd)"
root="$(dirname "$here")"
src="$here/cueroster_audio.c $here/cueroster_osdecode.c $here/cueroster_loudness.c $here/cueroster_master.c $here/cueroster_waveform.c $here/cueroster_ltc.c"

case "$(uname -s)" in
  Darwin)
    out="$root/src/CueRoster.Audio/runtimes/osx/native"
    mkdir -p "$out"
    cc -O2 -Wall -dynamiclib -arch arm64 -arch x86_64 -mmacosx-version-min=11.0 \
      -framework CoreFoundation -framework CoreAudio -framework AudioToolbox \
      -o "$out/libcueroster_audio.dylib" $src
    echo "Built $out/libcueroster_audio.dylib"
    ;;
  Linux)
    case "$(uname -m)" in
      x86_64) arch=x64 ;;
      aarch64|arm64) arch=arm64 ;;
      *) echo "Unsupported architecture: $(uname -m)" >&2; exit 1 ;;
    esac
    out="$root/src/CueRoster.Audio/runtimes/linux-$arch/native"
    mkdir -p "$out"
    cc -O2 -Wall -shared -fPIC -o "$out/libcueroster_audio.so" $src -ldl -lpthread -lm
    echo "Built $out/libcueroster_audio.so"
    ;;
  *)
    echo "Use native/build.ps1 on Windows." >&2
    exit 1
    ;;
esac

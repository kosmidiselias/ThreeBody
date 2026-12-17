#!/usr/bin/env bash
# Regenerate the background music: render with tools/MusicGen, encode to AAC, copy into the phone and TV apps.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
WAV="$(mktemp -d)/music.wav"
dotnet run -c Release --project "$ROOT/tools/MusicGen" -- "$WAV"
afconvert -f m4af -d aac -b 96000 "$WAV" "$ROOT/ThreeBody/Resources/Raw/music.m4a"
cp "$ROOT/ThreeBody/Resources/Raw/music.m4a" "$ROOT/ThreeBody.TvOS/Resources/music.m4a"
rm -f "$WAV"
echo "Updated ThreeBody/Resources/Raw/music.m4a and ThreeBody.TvOS/Resources/music.m4a"

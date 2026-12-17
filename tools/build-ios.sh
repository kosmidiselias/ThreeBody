#!/usr/bin/env bash
# Build an unsigned iPhone .ipa on this Mac, for tools/sign-install.sh.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
APP="$ROOT/ThreeBody/bin/Release/net10.0-ios/ios-arm64/ThreeBody.app"
OUT="$ROOT/artifacts/ios/local"
rm -rf "$APP"
dotnet build "$ROOT/ThreeBody/ThreeBody.csproj" -c Release -f net10.0-ios -p:RuntimeIdentifier=ios-arm64 \
  -p:EnableCodeSigning=false -p:CodesignKey= -p:CodesignProvision= -v:q -nologo
[ -d "$APP" ] || { echo "Error: build did not produce $APP" >&2; exit 1; }
WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT
mkdir -p "$WORK/Payload" "$OUT"
ditto "$APP" "$WORK/Payload/ThreeBody.app"
rm -f "$OUT/ThreeBody-unsigned.ipa"
(cd "$WORK" && zip -qry "$OUT/ThreeBody-unsigned.ipa" Payload)
echo "Built: $OUT/ThreeBody-unsigned.ipa"

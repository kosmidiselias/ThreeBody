#!/usr/bin/env bash
# Build the Apple TV app, sign it with YOUR Apple certificate, then install and open it on a paired Apple TV.
# (Adapted from ShadowBox's tools/install-tv.sh.)
#
#   tools/install-tv.sh                       the only paired Apple TV that is on
#   --tv NAME        which Apple TV (name or UDID), if there are several
#   --no-build       install the last build instead of building again (a full build takes several minutes)
#   --no-launch      install without opening the app
#   --team ID        Apple team (default: found from your certificate)
#   --bundle-id ID   sign under another bundle id, if com.kosmilab.threebody.tv is taken by another Apple team
#
# First time: on the TV open Settings > Remotes and Devices > Remote App and Devices, then pair it in
# Xcode > Window > Devices and Simulators, and turn on the TV's Settings > Privacy & Security > Developer Mode.
# A free Apple ID in Xcode > Settings > Accounts is enough, but then the app has to be reinstalled every 7 days.
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
BUILT="$ROOT/ThreeBody.TvOS/bin/Release/net10.0-tvos/tvos-arm64/ThreeBody.TvOS.app"
TEAM="${THREEBODY_TEAM:-}"; TV=""; NEWID=""; BUILD=true; LAUNCH=true
die() { echo "Error: $*" >&2; exit 1; }
while [ $# -gt 0 ]; do
  case "$1" in
    --tv) TV="${2:?--tv needs a name or UDID}"; shift ;;
    --team) TEAM="${2:?--team needs an id}"; shift ;;
    --bundle-id) NEWID="${2:?--bundle-id needs an id}"; shift ;;
    --no-build) BUILD=false ;;
    --no-launch) LAUNCH=false ;;
    -h|--help) sed -n '2,14p' "$0"; exit 0 ;;
    *) echo "Unknown option: $1" >&2; exit 2 ;;
  esac
  shift
done

WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT

# --- the Apple TV (checked first: the build is slow) --------------------------------------------------------
xcrun devicectl list devices --json-output "$WORK/devices.json" >/dev/null 2>&1 || true
DEVINFO="$(python3 -I - "$WORK/devices.json" "$TV" <<'PY'
import json, sys
path, want = sys.argv[1], sys.argv[2].lower()
try: devs = json.load(open(path))["result"]["devices"]
except Exception: devs = []
found = []
for d in devs:
    hw, conn, props = d.get("hardwareProperties", {}), d.get("connectionProperties", {}), d.get("deviceProperties", {})
    if hw.get("deviceType") != "appleTV" or hw.get("reality", "physical") != "physical" or "udid" not in hw: continue
    if conn.get("pairingState") != "paired" or conn.get("tunnelState") == "unavailable": continue
    name = props.get("name", "Apple TV")
    if want and want not in (name.lower(), hw["udid"].lower()): continue
    found.append([hw["udid"], props.get("osVersionNumber", "?"), props.get("developerModeStatus", "?"), name])
if len(found) > 1:
    sys.exit("Error: several Apple TVs found, pick one with --tv: " + ", ".join(f[3] for f in found))
if found: print("\t".join(found[0]))
PY
)" || exit 1
UDID="$(printf '%s' "$DEVINFO" | cut -f1)"
[ -n "$UDID" ] || die "no paired Apple TV found${TV:+ called \"$TV\"}. Turn it on, put it on this Mac's network, and pair it (see --help)."
[ "$(printf '%s' "$DEVINFO" | cut -f3)" != disabled ] || die "turn on Settings > Privacy & Security > Developer Mode on the Apple TV."
echo "Apple TV: $(printf '%s' "$DEVINFO" | cut -f4), tvOS $(printf '%s' "$DEVINFO" | cut -f2)"

# --- build (unsigned) ---------------------------------------------------------------------------------------
if $BUILD; then
  echo "Building (several minutes the first time)..."
  dotnet build "$ROOT/ThreeBody.TvOS/ThreeBody.TvOS.csproj" -c Release -f net10.0-tvos -p:RuntimeIdentifier=tvos-arm64 \
    -p:EnableCodeSigning=false -p:CodesignKey= -p:CodesignProvision= -v:q -nologo -clp:ErrorsOnly
fi
[ -d "$BUILT" ] || die "no build at ${BUILT#"$ROOT"/}. Run this again without --no-build."
APP="$WORK/ThreeBody.TvOS.app"   # sign a copy, so the build output stays unsigned
ditto "$BUILT" "$APP"
[ -z "$NEWID" ] || /usr/libexec/PlistBuddy -c "Set :CFBundleIdentifier $NEWID" "$APP/Info.plist"
BUNDLE="$(/usr/libexec/PlistBuddy -c 'Print :CFBundleIdentifier' "$APP/Info.plist")"

# --- certificate + profile ----------------------------------------------------------------------------------
# Prints "<profile path>\t<certificate SHA-1>" for an unexpired tvOS profile that covers this app, this Apple TV
# and a certificate whose private key is on this Mac; writes the entitlements to $WORK/ent.plist.
find_profile() {
  python3 -I - "$BUNDLE" "$UDID" "$TEAM" "$WORK/ent.plist" <<'PY'
import datetime, glob, hashlib, os, plistlib, re, subprocess, sys
bundle, udid, team, out = sys.argv[1:]
ids = subprocess.run(["security", "find-identity", "-v", "-p", "codesigning"], capture_output=True, text=True).stdout
have = set(re.findall(r"\b[0-9A-F]{40}\b", ids))
soon = datetime.datetime.now(datetime.timezone.utc).replace(tzinfo=None) + datetime.timedelta(hours=12)
best = None
for d in ("~/Library/Developer/Xcode/UserData/Provisioning Profiles", "~/Library/MobileDevice/Provisioning Profiles"):
    for f in glob.glob(os.path.join(os.path.expanduser(d), "*.mobileprovision")):
        raw = subprocess.run(["security", "cms", "-D", "-i", f], capture_output=True).stdout
        try: p = plistlib.loads(raw)
        except Exception: continue
        ent, t = p["Entitlements"], p["TeamIdentifier"][0]
        appid = ent.get("application-identifier", "")
        if "tvOS" not in p.get("Platform", []) or (team and t != team): continue
        if appid.split(".", 1)[-1] not in (bundle, "*"): continue
        if udid.lower() not in [u.lower() for u in p.get("ProvisionedDevices", [])]: continue
        if p["ExpirationDate"] < soon: continue
        certs = [hashlib.sha1(c).hexdigest().upper() for c in p["DeveloperCertificates"]]
        cert = next((c for c in certs if c in have), None)
        if cert and (best is None or p["ExpirationDate"] > best[0]):
            e = dict(ent)
            e["application-identifier"] = appid.split(".", 1)[0] + "." + bundle
            e.pop("keychain-access-groups", None)
            best = (p["ExpirationDate"], f, cert, e)
if best:
    plistlib.dump(best[3], open(out, "wb"))
    print("\t".join([best[1], best[2]]))
    print(f"Profile valid until {best[0]:%Y-%m-%d %H:%M} UTC", file=sys.stderr)
PY
}

# Builds a tiny stub app with the same bundle id, so that Xcode registers the TV and creates the profile.
make_profile() {
  local team="$TEAM" s="$WORK/stub"
  if [ -z "$team" ]; then
    team="$(security find-certificate -c 'Apple Development' -p 2>/dev/null | openssl x509 -noout -subject 2>/dev/null \
            | sed -nE 's/.*OU ?= ?([A-Z0-9]{10}).*/\1/p' || true)"
  fi
  [ -n "$team" ] || die "no Apple team found. Add your Apple ID in Xcode > Settings > Accounts, then pass --team <Team ID>."
  echo "Asking Xcode for a tvOS profile (team $team)..."
  mkdir -p "$s/Stub.xcodeproj"
  echo 'int main(void) { return 0; }' > "$s/main.c"
  cat > "$s/Stub.xcodeproj/project.pbxproj" <<PBX
// !\$*UTF8*\$!
{ archiveVersion = 1; classes = {}; objectVersion = 56; objects = {
A1 = {isa = PBXFileReference; lastKnownFileType = sourcecode.c.c; path = main.c; sourceTree = "<group>"; };
A2 = {isa = PBXFileReference; explicitFileType = wrapper.application; path = Stub.app; sourceTree = BUILT_PRODUCTS_DIR; };
A3 = {isa = PBXBuildFile; fileRef = A1; };
A4 = {isa = PBXGroup; children = (A1, A2); sourceTree = "<group>"; };
A5 = {isa = PBXSourcesBuildPhase; buildActionMask = 2147483647; files = (A3); runOnlyForDeploymentPostprocessing = 0; };
A6 = {isa = PBXNativeTarget; name = Stub; productName = Stub; productReference = A2; productType = "com.apple.product-type.application"; buildPhases = (A5); buildRules = (); dependencies = (); buildConfigurationList = B1; };
B1 = {isa = XCConfigurationList; buildConfigurations = (B2); defaultConfigurationName = Debug; };
B2 = {isa = XCBuildConfiguration; name = Debug; buildSettings = { SDKROOT = appletvos; PRODUCT_NAME = Stub; PRODUCT_BUNDLE_IDENTIFIER = "$BUNDLE"; GENERATE_INFOPLIST_FILE = YES; TVOS_DEPLOYMENT_TARGET = 15.0; CODE_SIGN_STYLE = Automatic; DEVELOPMENT_TEAM = "$team"; TARGETED_DEVICE_FAMILY = 3; }; };
B3 = {isa = XCConfigurationList; buildConfigurations = (B4); defaultConfigurationName = Debug; };
B4 = {isa = XCBuildConfiguration; name = Debug; buildSettings = {}; };
C1 = {isa = PBXProject; buildConfigurationList = B3; compatibilityVersion = "Xcode 14.0"; mainGroup = A4; targets = (A6); };
}; rootObject = C1; }
PBX
  # Aim at the TV so Xcode registers it; if this Xcode can't target its tvOS version, try a generic build.
  local dest
  for dest in "id=$UDID" "generic/platform=tvOS"; do
    if (cd "$s" && xcodebuild -project Stub.xcodeproj -scheme Stub -configuration Debug -destination "$dest" \
          -destination-timeout 60 -derivedDataPath "$s/dd" -allowProvisioningUpdates \
          -allowProvisioningDeviceRegistration build >"$WORK/stub.log" 2>&1); then return 0; fi
    grep -E 'error:|Developer Mode' "$WORK/stub.log" | sort -u | head -5 >&2 || true
  done
  return 1
}

P="$(find_profile)"
if [ -z "$P" ]; then
  make_profile || die "Xcode could not create a signing profile (messages above). If the bundle id is taken, pass another with --bundle-id"
  P="$(find_profile)"
  [ -n "$P" ] || die "Xcode made a profile, but none covers this Apple TV ($UDID). Keep the TV awake and run this again."
fi
PROFILE="$(printf '%s' "$P" | cut -f1)"; CERT="$(printf '%s' "$P" | cut -f2)"

# --- sign (inside out) --------------------------------------------------------------------------------------
rm -rf "$APP/_CodeSignature"
cp "$PROFILE" "$APP/embedded.mobileprovision"
xattr -cr "$APP"
find "$APP" -depth \( -name '*.dylib' -o -name '*.framework' \) -print0 | while IFS= read -r -d '' f; do
  codesign --force --sign "$CERT" --timestamp=none "$f"
done
codesign --force --sign "$CERT" --timestamp=none --entitlements "$WORK/ent.plist" "$APP"
codesign --verify --deep --strict "$APP"
echo "Signed: $BUNDLE"

# --- install + open -----------------------------------------------------------------------------------------
xcrun devicectl device install app --device "$UDID" "$APP"
echo "Installed."
$LAUNCH || exit 0
xcrun devicectl device process launch --terminate-existing --device "$UDID" "$BUNDLE" \
  || die "installed, but it would not open. Wake the TV and open Three-Body Chaos from its home screen."

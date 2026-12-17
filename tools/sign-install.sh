#!/usr/bin/env bash
# Sign the unsigned .ipa from tools/build-local.sh with YOUR Apple certificate and install it on a plugged-in iPhone.
#
#   tools/sign-install.sh                     newest artifacts/ios/**/ThreeBody-unsigned.ipa
#   tools/sign-install.sh path/to/App.ipa     a specific .ipa
#   --team ID        Apple team (default: found from your certificate or Xcode account)
#   --bundle-id ID   sign under another bundle id, if com.kosmilab.threebody is taken by another Apple team
#   --no-install     only write the signed .ipa
#
# A free Apple ID in Xcode > Settings > Accounts is enough. Signing happens only on this Mac: no certificate or
# password leaves it. If there is no matching profile, a tiny stub app with the same bundle id is built so
# that Xcode creates the certificate and profile. (Adapted from ShadowBox's tools/sign-install.sh.)
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
IPA=""; TEAM="${THREEBODY_TEAM:-}"; INSTALL=true; NEWID=""; HEALTH=0
while [ $# -gt 0 ]; do
  case "$1" in
    --team) TEAM="${2:?--team needs an id}"; shift ;;
    --bundle-id) NEWID="${2:?--bundle-id needs an id}"; shift ;;
    --no-install) INSTALL=false ;;
    -h|--help) sed -n '2,13p' "$0"; exit 0 ;;
    -*) echo "Unknown option: $1" >&2; exit 2 ;;
    *) IPA="$1" ;;
  esac
  shift
done
die() { echo "Error: $*" >&2; exit 1; }

if [ -z "$IPA" ]; then
  IPA="$(find "$ROOT/artifacts/ios" -name 'ThreeBody-unsigned.ipa' -print0 2>/dev/null | xargs -0 ls -t 2>/dev/null | head -1 || true)"
fi
[ -n "$IPA" ] && [ -f "$IPA" ] || die "no .ipa found. Run tools/build-local.sh first."

WORK="$(mktemp -d)"; trap 'rm -rf "$WORK"' EXIT
mkdir "$WORK/ipa"; unzip -q "$IPA" -d "$WORK/ipa"
APP="$(find "$WORK/ipa/Payload" -maxdepth 1 -name '*.app' | head -1)"
[ -n "$APP" ] || die "no .app inside $IPA"
[ -z "$NEWID" ] || /usr/libexec/PlistBuddy -c "Set :CFBundleIdentifier $NEWID" "$APP/Info.plist"
BUNDLE="$(/usr/libexec/PlistBuddy -c 'Print :CFBundleIdentifier' "$APP/Info.plist")"
echo "App: $BUNDLE  (from ${IPA#$ROOT/})"

# --- the iPhone -------------------------------------------------------------------------------------------
xcrun devicectl list devices --json-output "$WORK/devices.json" >/dev/null 2>&1 || true
DEVINFO="$(python3 -I - "$WORK/devices.json" <<'PY'
import json, sys
try: devs = json.load(open(sys.argv[1]))["result"]["devices"]
except Exception: devs = []
for d in devs:
    hw, conn, props = d.get("hardwareProperties", {}), d.get("connectionProperties", {}), d.get("deviceProperties", {})
    if hw.get("deviceType") == "iPhone" and hw.get("reality", "physical") == "physical" \
       and conn.get("pairingState") == "paired" and conn.get("tunnelState") != "unavailable":
        print("\t".join([hw["udid"], props.get("osVersionNumber", "?"), props.get("name", "iPhone")])); break
PY
)"
UDID="$(printf '%s' "$DEVINFO" | cut -f1)"
[ -n "$UDID" ] || die "no iPhone found. Plug it in, unlock it, tap Trust, and turn on Developer Mode."
echo "iPhone: $(printf '%s' "$DEVINFO" | cut -f3), iOS $(printf '%s' "$DEVINFO" | cut -f2)"

# --- certificate + profile --------------------------------------------------------------------------------
# Prints "<profile path>\t<certificate SHA-1>\t<team>" for an unexpired profile that covers this app, this iPhone
# and a certificate whose private key is on this Mac; writes the entitlements to $WORK/ent.plist.
find_profile() {
  python3 -I - "$BUNDLE" "$UDID" "$TEAM" "$WORK/ent.plist" "$HEALTH" <<'PY'
import datetime, glob, hashlib, os, plistlib, re, subprocess, sys
bundle, udid, team, out, health = sys.argv[1:]
HK = "com.apple.developer.healthkit"
ids = subprocess.run(["security", "find-identity", "-v", "-p", "codesigning"], capture_output=True, text=True).stdout
have = set(re.findall(r"\b[0-9A-F]{40}\b", ids))
best = None
for d in ("~/Library/Developer/Xcode/UserData/Provisioning Profiles", "~/Library/MobileDevice/Provisioning Profiles"):
    for f in glob.glob(os.path.join(os.path.expanduser(d), "*.mobileprovision")):
        raw = subprocess.run(["security", "cms", "-D", "-i", f], capture_output=True).stdout
        try: p = plistlib.loads(raw)
        except Exception: continue
        ent, t = p["Entitlements"], p["TeamIdentifier"][0]
        appid = ent.get("application-identifier", "")
        if "iOS" not in p.get("Platform", []) or (team and t != team): continue
        if appid.split(".", 1)[-1] not in (bundle, "*"): continue
        if health == "1" and not ent.get(HK): continue
        if udid not in p.get("ProvisionedDevices", []): continue
        if p["ExpirationDate"] < datetime.datetime.utcnow() + datetime.timedelta(hours=12): continue
        certs = [hashlib.sha1(c).hexdigest().upper() for c in p["DeveloperCertificates"]]
        cert = next((c for c in certs if c in have), None)
        if cert and (best is None or p["ExpirationDate"] > best[0]):
            e = dict(ent)
            e["application-identifier"] = appid.split(".", 1)[0] + "." + bundle
            e.pop("keychain-access-groups", None)
            for k in [k for k in e if k.startswith(HK)]: del e[k]
            if health == "1": e[HK], e[HK + ".access"] = True, []
            best = (p["ExpirationDate"], f, cert, t, e)
if best:
    plistlib.dump(best[4], open(out, "wb"))
    print("\t".join([best[1], best[2], best[3]]))
    print(f"Profile valid until {best[0]:%Y-%m-%d %H:%M} UTC", file=sys.stderr)
PY
}

make_profile() {
  local team="$TEAM"
  if [ -z "$team" ]; then
    team="$(security find-certificate -c 'Apple Development' -p 2>/dev/null | openssl x509 -noout -subject 2>/dev/null \
            | sed -nE 's/.*OU ?= ?([A-Z0-9]{10}).*/\1/p' || true)"
  fi
  if [ -z "$team" ]; then
    team="$(defaults export com.apple.dt.Xcode - 2>/dev/null | python3 -I -c '
import plistlib, sys
try: d = plistlib.loads(sys.stdin.buffer.read())
except Exception: d = {}
for teams in (d.get("IDEProvisioningTeamByIdentifier") or d.get("IDEProvisioningTeams") or {}).values():
    for t in teams if isinstance(teams, list) else [teams]:
        if isinstance(t, dict) and t.get("teamID"): print(t["teamID"]); sys.exit()' || true)"
  fi
  [ -n "$team" ] || die "no Apple team found. Add your Apple ID in Xcode > Settings > Accounts, then pass --team <Team ID>."
  echo "Asking Xcode for a certificate and profile (team $team)..."
  local s="$WORK/stub"; mkdir -p "$s/Stub.xcodeproj"
  echo 'int main(void) { return 0; }' > "$s/main.c"
  # The profile only allows HealthKit if the stub asks for it.
  local entsetting=""
  if [ "$HEALTH" = 1 ]; then
    die "HealthKit is not used by this app"
    entsetting='CODE_SIGN_ENTITLEMENTS = Stub.entitlements;'
  fi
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
B2 = {isa = XCBuildConfiguration; name = Debug; buildSettings = { SDKROOT = iphoneos; PRODUCT_NAME = Stub; PRODUCT_BUNDLE_IDENTIFIER = "$BUNDLE"; $entsetting GENERATE_INFOPLIST_FILE = YES; IPHONEOS_DEPLOYMENT_TARGET = 15.0; CODE_SIGN_STYLE = Automatic; DEVELOPMENT_TEAM = "$team"; TARGETED_DEVICE_FAMILY = "1,2"; }; };
B3 = {isa = XCConfigurationList; buildConfigurations = (B4); defaultConfigurationName = Debug; };
B4 = {isa = XCBuildConfiguration; name = Debug; buildSettings = {}; };
C1 = {isa = PBXProject; buildConfigurationList = B3; compatibilityVersion = "Xcode 14.0"; mainGroup = A4; targets = (A6); };
}; rootObject = C1; }
PBX
  # Aim at the iPhone so Xcode registers it; if this Xcode can't target its iOS version, try a generic build.
  local dest
  for dest in "id=$UDID" "generic/platform=iOS"; do
    if (cd "$s" && xcodebuild -project Stub.xcodeproj -scheme Stub -configuration Debug -destination "$dest" \
          -destination-timeout 60 -derivedDataPath "$s/dd" -allowProvisioningUpdates \
          -allowProvisioningDeviceRegistration build >"$WORK/stub.log" 2>&1); then return 0; fi
    grep -E 'error:|Developer Mode' "$WORK/stub.log" | sort -u | head -5 >&2 || true
  done
  return 1
}

# Remove Xcode's cached copies of its own profiles for this app, so it fetches one with the current device list.
drop_cached_profiles() {
  python3 -I - "$BUNDLE" <<'PY'
import glob, os, plistlib, subprocess, sys
for f in glob.glob(os.path.expanduser("~/Library/Developer/Xcode/UserData/Provisioning Profiles/*.mobileprovision")):
    raw = subprocess.run(["security", "cms", "-D", "-i", f], capture_output=True).stdout
    try: p = plistlib.loads(raw)
    except Exception: continue
    if p.get("IsXcodeManaged") and p["Entitlements"].get("application-identifier", "").split(".", 1)[-1] == sys.argv[1]:
        os.remove(f)
PY
}

P="$(find_profile)"
if [ -z "$P" ]; then
  drop_cached_profiles
  make_profile || die "Xcode could not create a signing profile (messages above). If the bundle id is taken, pass another with --bundle-id."
  P="$(find_profile)"
  [ -n "$P" ] || die "Xcode made a profile, but none covers this iPhone ($UDID). Turn on Developer Mode on it, unlock it, then run this again."
fi
PROFILE="$(printf '%s' "$P" | cut -f1)"; CERT="$(printf '%s' "$P" | cut -f2)"

# --- sign (inside out) ------------------------------------------------------------------------------------
rm -rf "$APP/_CodeSignature"
cp "$PROFILE" "$APP/embedded.mobileprovision"
xattr -cr "$APP"
find "$APP" -depth \( -name '*.dylib' -o -name '*.framework' \) -print0 | while IFS= read -r -d '' f; do
  codesign --force --sign "$CERT" --timestamp=none "$f"
done
codesign --force --sign "$CERT" --timestamp=none --entitlements "$WORK/ent.plist" "$APP"
codesign --verify --deep --strict "$APP"
OUT="$(cd "$(dirname "$IPA")" && pwd)/ThreeBody-signed.ipa"
rm -f "$OUT"; (cd "$WORK/ipa" && zip -qry "$OUT" Payload)
echo "Signed: $OUT"

$INSTALL || exit 0
xcrun devicectl device install app --device "$UDID" "$APP"
echo "Installed. If it won't open: iPhone Settings > General > VPN & Device Management > trust your Apple ID."

#!/bin/bash
# Installs the newest native build on a connected Quest as an in-place update, then launches it.
#   scripts/deploy-quest.sh [path/to/TurboVerseVR.apk]
# Exit codes: 0 deployed, 3 skipped because no Quest is ready, anything else failed.
# It never uninstalls the app, because that would erase progress and scores.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)/TurboVerseVR"
apk="${1:-$root/Builds/TurboVerseVR.apk}"
signed="$root/Builds/TurboVerseVR-Premium-signed.apk"
app=com.wiibloke.turboversevr
adb="${ADB:-adb}"
# The installed app uses this identity; Unity signs with a different debug key, which Android rejects as an update.
identity="${QUEST_SIGNING_DIR:-$HOME/Library/Application Support/iwer-native/debug-key}"

skip() { echo "SKIPPED: $*"; exit 3; }
fail() { echo "FAILED: $*" >&2; exit 1; }

command -v "$adb" >/dev/null || skip "adb is not installed"
devices="$("$adb" devices -l | sed 1d)"
quests="$(awk '$2=="device" && /model:Quest/ {print $1}' <<<"$devices")"
if [ -n "${QUEST_SERIAL:-}" ]; then
  grep -qxF "$QUEST_SERIAL" <<<"$quests" || skip "Quest $QUEST_SERIAL is not connected and authorized"
  quests="$QUEST_SERIAL"
fi
if [ -z "$quests" ]; then
  # An unauthorized device does not report its model, so it cannot be recognised as a Quest yet.
  if grep -q "unauthorized" <<<"$devices"; then skip "a device is connected but USB debugging is not approved; accept the prompt in the headset"; fi
  skip "no Quest is connected"
fi
[ "$(wc -l <<<"$quests")" -eq 1 ] || fail "several Quests are connected; set QUEST_SERIAL to one of: $(tr '\n' ' ' <<<"$quests")"

[ -f "$apk" ] || fail "no APK at $apk; run the Android build first"
[ -f "$identity/key.pem" ] && [ -f "$identity/cert.pem" ] || fail "the installed app's signing identity is missing from $identity"
version="$(awk '/^m_EditorVersion:/ {print $2}' "$root/ProjectSettings/ProjectVersion.txt")"
android="${UNITY_ANDROID:-/Applications/Unity/Hub/Editor/$version/PlaybackEngines/AndroidPlayer}"
signer="$(ls -d "$android"/SDK/build-tools/*/apksigner 2>/dev/null | tail -n 1)" || true
[ -n "$signer" ] || fail "apksigner was not found under $android"
export JAVA_HOME="$android/OpenJDK"
export PATH="$JAVA_HOME/bin:$PATH"

echo "APK built $(date -r "$apk" '+%Y-%m-%d %H:%M:%S'): $apk"
umask 077
key="$(mktemp)"
trap 'rm -f "$key"' EXIT
openssl pkcs8 -topk8 -nocrypt -in "$identity/key.pem" -outform DER -out "$key"
"$signer" sign --v1-signing-enabled false --v2-signing-enabled true --v3-signing-enabled true \
  --key "$key" --cert "$identity/cert.pem" --out "$signed" "$apk"
rm -f "$key"

quest() { "$adb" -s "$quests" "$@"; }
quest install -r "$signed" || fail "the update was not installed; the existing app was left in place"
quest shell input keyevent KEYCODE_WAKEUP
quest logcat -c || true
quest shell am start -n "$app/com.unity3d.player.UnityPlayerGameActivity" >/dev/null
sleep "${QUEST_SETTLE:-8}"
quest shell pidof "$app" >/dev/null || fail "installed, but the game is not running after launch"
echo "DEPLOYED to Quest $quests and running;$(quest shell dumpsys package "$app" | tr -d '\r' | awk -F= '/lastUpdateTime/ {print " updated " $2; exit}')"
errors="$(quest logcat -d -s Unity AndroidRuntime | grep -E 'Exception|FATAL' | head -n 5 || true)"
[ -z "$errors" ] || { echo "Startup errors in the headset log:"; echo "$errors"; }

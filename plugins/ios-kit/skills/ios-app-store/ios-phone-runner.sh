#!/bin/bash
# Builds, signs, installs and launches iOS apps on the owner's iPhone, one app per request.
# Start it in Terminal at the Mac, not over SSH: only the desktop session can use the signing key.
# Installed on the Mac as ~/ios-phone-runner/ios-phone-runner.sh; how apps use it: the ios-app-store skill's mac.md.
#
# Each app has ~/ios-phone-runner/apps/<app>.conf, a bash file that sets:
#   BUILD   the command that builds the signed app (run with eval, may chain with &&)
#   APP     the path of the .app it produces
#   BUNDLE  the app's bundle identifier
# Request:  touch ~/ios-phone-runner/apps/<app>.request
# Result:   apps/<app>.status (running / ok / failed, with the time) and apps/<app>.log
set -u
R=~/ios-phone-runner
# The phone's UDID (from `xcrun devicectl list devices`), kept on the Mac so this script holds no machine values.
PHONE=$(cat "$R/phone" 2>/dev/null) || { echo "Put the iPhone's UDID in $R/phone first."; exit 1; }
# A per-user .NET install (~/.dotnet) isn't on PATH in every shell.
[ -d ~/.dotnet ] && export DOTNET_ROOT=~/.dotnet PATH=~/.dotnet:$PATH
# No MSBuild server or reused nodes: one started from SSH would run codesign where the keychain is locked.
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_CLI_USE_MSBUILD_SERVER=0 MSBUILDDISABLENODEREUSE=1

mkdir -p "$R/apps" && cd "$R/apps" || exit 1
echo "iOS phone runner: waiting for requests. Keep this window open; Ctrl-C stops it."
while true; do
  for request in *.request; do
    [ -e "$request" ] || continue
    app=${request%.request}
    rm -f "$request"
    echo "running $(date '+%F %T')" > "$app.status"
    echo "$(date '+%T') $app: building and installing…"
    # A subshell, so one app's settings never leak into the next.
    (
      source "./$app.conf" &&
        eval "$BUILD" &&
        xcrun devicectl device install app --device "$PHONE" "$APP" &&
        xcrun devicectl device process launch --device "$PHONE" "$BUNDLE"
    ) > "$app.log" 2>&1
    if [ $? -eq 0 ]; then result=ok; else result=failed; fi
    echo "$result $(date '+%F %T')" > "$app.status"
    echo "$(date '+%T') $app: $result (log: $R/apps/$app.log)"
  done
  sleep 2
done

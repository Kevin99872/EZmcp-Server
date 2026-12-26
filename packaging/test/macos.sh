#!/usr/bin/env bash
# Installs the app from the .zip by following the release notes. Usage: macos.sh <package.zip> <folder for screenshots>
set -euo pipefail
[ "${CI:-}" = true ] || { echo "only for throwaway machines"; exit 2; }
here="$(cd "$(dirname "$0")" && pwd)"
app=/Applications/EZmcp-Server.app
echo "== macOS $(sw_vers -productVersion) $(uname -m)"

unpacked="$(mktemp -d)"
ditto -x -k "$1" "$unpacked"
mv "$unpacked/EZmcp-Server.app" /Applications/
plutil -lint "$app/Contents/Info.plist"
[ "$(lipo -archs "$app/Contents/MacOS/EZmcp-Server")" = "$(uname -m)" ] || { echo "wrong processor type"; exit 1; }

echo "== mark it as downloaded, then clear that the documented way"
xattr -w com.apple.quarantine "0081;00000000;Safari;" "$app"
spctl --assess --type execute "$app" 2>&1 || echo "(blocked before clearing, as the release notes say)"
xattr -dr com.apple.quarantine /Applications/EZmcp-Server.app

echo "== desktop app"
open "$app"
sleep 15
pid="$(pgrep -f "$app/Contents/MacOS/EZmcp-Server" | head -1 || true)"
screencapture -x "$2/macos-$(sw_vers -productVersion)-$(uname -m).png" || echo "(no screenshot)"
[ -n "$pid" ] || { echo "the app is not running"; cat ~/Library/Logs/DiagnosticReports/EZmcp* 2>/dev/null | head -60; exit 1; }
kill "$pid"

echo "== command line"
sudo mkdir -p /usr/local/bin
sudo ln -s /Applications/EZmcp-Server.app/Contents/MacOS/EZmcpServer.Cli /usr/local/bin/ezmcp
bash "$here/smoke.sh" /usr/local/bin/ezmcp
echo "package test passed"

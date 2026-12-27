#!/usr/bin/env bash
# Installs the .deb on a clean Debian or Ubuntu container and tries it. Usage: linux.sh <package.deb> <folder for screenshots>
set -euo pipefail
[ "${CI:-}" = true ] || { echo "only for throwaway machines"; exit 2; }
here="$(cd "$(dirname "$0")" && pwd)"
export DEBIAN_FRONTEND=noninteractive
. /etc/os-release
echo "== $PRETTY_NAME"

apt-get update -qq
apt-get install -y -qq "$1" > /dev/null
echo "== the package must bring every library it needs, so this runs before any test tool is installed"
missing="$(find /usr/lib/ezmcp-server -type f \( -name '*.so' -o -perm -u+x \) ! -name 'libcoreclrtraceptprovider.so' -exec ldd {} + 2>/dev/null | grep 'not found' || true)"
[ -z "$missing" ] || { echo "$missing"; exit 1; }
ezmcp --lang en status
ezmcp-server > /tmp/nodisplay.log 2>&1 && { echo "started without a display?"; exit 1; }
grep -q XOpenDisplay /tmp/nodisplay.log || { cat /tmp/nodisplay.log; exit 1; }

apt-get install -y -qq curl xvfb xdotool imagemagick > /dev/null
bash "$here/smoke.sh" ezmcp

echo "== desktop app"
# Without a font cache the system scans every font first, which once made the app crash on Ubuntu 26.04
rm -rf /var/cache/fontconfig/* ~/.cache/fontconfig
Xvfb :9 -screen 0 1280x900x24 > /dev/null 2>&1 &
export DISPLAY=:9
sleep 2
ezmcp-server > /tmp/gui.log 2>&1 &
app=$!
found=
for _ in $(seq 40); do
    kill -0 $app 2>/dev/null || { cat /tmp/gui.log; echo "the app quit"; exit 1; }
    if xdotool search --onlyvisible --name EZmcp-Server > /dev/null 2>&1; then found=1; break; fi
    sleep 1
done
[ -n "$found" ] || { cat /tmp/gui.log; echo "no window appeared"; exit 1; }
sleep 5
kill -0 $app 2>/dev/null || { cat /tmp/gui.log; echo "the app quit after opening"; exit 1; }
import -window root "$2/linux-$ID-$VERSION_ID.png"
kill $app

echo "== removal"
apt-get remove -y -qq ezmcp-server > /dev/null
[ ! -e /usr/bin/ezmcp ] && [ ! -e /usr/lib/ezmcp-server ] || { echo "files were left behind"; exit 1; }
[ -d "$HOME/.ezmcp" ] || { echo "the settings were removed"; exit 1; }
echo "package test passed on $PRETTY_NAME"

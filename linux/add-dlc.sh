#!/usr/bin/env bash
# Ken's Rage 2 Recomp - add your own DLC packages (the files inside your DLC download, not .zip files).
# Usage: ./add-dlc.sh file1 [file2 ...]   They install the next time the game starts.
set -uo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
DEST="$HERE/bin/dlc"
[ $# -gt 0 ] || { echo "Usage: ./add-dlc.sh <dlc package files...>"; exit 1; }
mkdir -p "$DEST"
added=0; skipped=0
for f in "$@"; do
  name="$(basename "$f")"
  if [ ! -f "$f" ] || [ "$(stat -c %s "$f")" -lt 1169 ]; then echo "  skipped $name: not a content package"; skipped=$((skipped+1)); continue; fi
  magic="$(head -c 4 "$f")"
  case "$magic" in LIVE|PIRS|"CON ") ;; *) echo "  skipped $name: not an Xbox 360 content package (unzip .zip files first)"; skipped=$((skipped+1)); continue;; esac
  title="$(od -An -tx1 -j $((0x360)) -N4 "$f" | tr -d ' \n' | tr 'a-f' 'A-F')"
  if [ "$title" != "4B5607E3" ]; then echo "  skipped $name: content for a different game ($title)"; skipped=$((skipped+1)); continue; fi
  cp -f "$f" "$DEST/" && { echo "  added $name"; added=$((added+1)); }
done
echo "$added added, $skipped skipped. Added packages install the next time the game starts."

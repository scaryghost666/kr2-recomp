#!/usr/bin/env bash
# Ken's Rage 2 Recomp - first-time setup on Linux / Steam Deck.
# Usage: ./setup.sh "/path/to/Ken's Rage 2.iso"
#        (or put exactly one .iso next to this script and run ./setup.sh)
# Checks that it's the supported version, then extracts it into ./game
set -euo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
GAME="$HERE/game"
PARTIAL="$HERE/game.partial"
WANT_SHA="4e02c1a4a72b188ce90e8543e87bfeda9a622318195e94528b35d5dd5d28fca0"

die() { echo; echo "ERROR: $*" >&2; exit 1; }

if [ -f "$GAME/default.xex" ]; then
  echo "The game is already set up in: $GAME"
  echo "To set it up again, delete or rename that folder first."
  exit 0
fi
if [ -d "$GAME" ] && [ -n "$(ls -A "$GAME" 2>/dev/null)" ]; then
  die "'$GAME' already has files in it. Move or rename it first so nothing gets overwritten."
fi

ISO="${1:-}"
if [ -z "$ISO" ]; then
  shopt -s nullglob nocaseglob
  isos=("$HERE"/*.iso)
  shopt -u nullglob nocaseglob
  [ ${#isos[@]} -eq 0 ] && die "No ISO given. Run: ./setup.sh \"/path/to/your Ken's Rage 2.iso\""
  [ ${#isos[@]} -gt 1 ] && die "More than one .iso here. Run: ./setup.sh \"/path/to/the right one.iso\""
  ISO="${isos[0]}"
fi
[ -f "$ISO" ] || die "File not found: $ISO"

need_kb=$(( $(stat -c %s "$ISO") / 1024 + 65536 ))
free_kb=$(df -Pk "$HERE" | awk 'NR==2 {print $4}')
[ "$free_kb" -ge "$need_kb" ] || die "Not enough free space: need about $((need_kb/1024)) MB, have $((free_kb/1024)) MB."

echo "Image:  $ISO"
echo "Output: $GAME"
echo "Extracting (a few minutes)..."
rm -rf "$PARTIAL"
"$HERE/bin/rexglue" vfs dump "$ISO" "$PARTIAL" > "$HERE/setup.log" 2>&1 || { rm -rf "$PARTIAL"; die "Couldn't read that disc image. Is it an Xbox 360 game disc? (details: setup.log)"; }

[ -f "$PARTIAL/default.xex" ] || { rm -rf "$PARTIAL"; die "This disc has no default.xex, so it isn't an Xbox 360 game disc."; }
echo "Checking it's the supported version..."
have=$(sha256sum "$PARTIAL/default.xex" | cut -d' ' -f1)
if [ "$have" != "$WANT_SHA" ]; then
  rm -rf "$PARTIAL"
  die "This isn't the supported version of Fist of the North Star: Ken's Rage 2.
The recomp needs the Xbox 360 USA/Europe disc (title 4B5607E3)."
fi
rmdir "$GAME" 2>/dev/null || true
mv "$PARTIAL" "$GAME"
echo
echo "Done. Game files verified and ready. Run ./play.sh to start."

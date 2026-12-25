#!/usr/bin/env bash
# Ken's Rage 2 Recomp - start the game on Linux / Steam Deck (settings: kr2.conf)
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
cd "$HERE" || exit 1

if [ ! -f "$HERE/game/default.xex" ]; then
  echo "The game isn't set up yet. Run:  ./setup.sh \"/path/to/your Ken's Rage 2.iso\""
  exit 1
fi

# Defaults, then the user's settings
GAME_RESOLUTION=auto; RENDER_SCALE=1; FULLSCREEN=true; WINDOW_WIDTH=1920; WINDOW_HEIGHT=1080
ASPECT_RATIO=16:9; ANISOTROPIC=5; FIX_MISSING_PARTS=true; VOLUME_PERCENT=100; MUTE=false
VIBRATION=true; LANGUAGE=english; EXTRA_ARGS=""
[ -f "$HERE/kr2.conf" ] && . "$HERE/kr2.conf"

is_deck=false
case "$(cat /sys/devices/virtual/dmi/id/product_name 2>/dev/null)" in Jupiter|Galileo) is_deck=true;; esac
[ -n "${SteamDeck:-}" ] && is_deck=true

if [ "$GAME_RESOLUTION" = "auto" ]; then
  if $is_deck; then GAME_RESOLUTION=1280x720; else GAME_RESOLUTION=1920x1080; fi
fi
GW="${GAME_RESOLUTION%x*}"; GH="${GAME_RESOLUTION#*x}"
case "$RENDER_SCALE" in 1|2|3) ;; *) echo "kr2.conf: RENDER_SCALE must be 1, 2 or 3; using 1" >&2; RENDER_SCALE=1 ;; esac
# Above 1x the game must read its off-screen images back at the right size, or enemies and body
# parts aren't drawn.
readback=false; [ "$RENDER_SCALE" -gt 1 ] && readback=true
case "$LANGUAGE" in
  french) lang=4 ;; italian) lang=6 ;; auto) lang=0 ;;
  english) lang=1 ;;
  *) echo "kr2.conf: unknown LANGUAGE '$LANGUAGE', using english" >&2; lang=1 ;;
esac
gain=$(awk -v v="$VOLUME_PERCENT" 'BEGIN { printf "%.2f", v / 100 }')

args=(
  "--title.game_root=$HERE/game"
  "--ui.fullscreen=$FULLSCREEN"
  "--ui.window_width=$WINDOW_WIDTH" "--ui.window_height=$WINDOW_HEIGHT"
  "--ui.aspect_ratio=$ASPECT_RATIO"
  "--ui.video_mode_width=$GW" "--ui.video_mode_height=$GH"
  "--gpu.resolution_scale_x=$RENDER_SCALE" "--gpu.resolution_scale_y=$RENDER_SCALE"
  "--gpu.anisotropic_override=$ANISOTROPIC"
  "--apu.gain=$gain" "--apu.mute=$MUTE"
  "--hid.vibration=$VIBRATION"
  "--kernel.user_language=$lang"
  "--gpu.xenos.readback_resolve=$readback"
)
[ "$FIX_MISSING_PARTS" = "true" ] && args+=("--gpu.xenos.allow_invalid_fetch_constants=true")
# Mods folder: only passed when it holds something besides its README
if [ -d "$HERE/mods" ]; then
  for m in "$HERE/mods"/* "$HERE/mods"/.[!.]*; do
    [ -e "$m" ] || continue
    case "$(basename "$m")" in README*|readme*) continue;; esac
    args+=("--title.game_vfs_overlay=$HERE/mods"); break
  done
fi
# shellcheck disable=SC2206
[ -n "$EXTRA_ARGS" ] && args+=($EXTRA_ARGS)

cd "$HERE/bin" || exit 1
exec ./kr2 "${args[@]}"

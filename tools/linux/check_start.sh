#!/usr/bin/env bash
# Starts a finished Linux release without a ROM: check_start.sh <folder with the .AppImage and the .zip> <version> <pictures folder>
# .github/workflows/linux.yml runs it on several distributions. It cannot play the game: the ROM is the player's own and is
# never uploaded. It checks what a new system usually breaks: libraries, the programs, the launcher's window, the AppImage.
set -uo pipefail
in="$(cd "$1" && pwd)"; version="$2"; mkdir -p "$3"; out="$(cd "$3" && pwd)"
work="$(mktemp -d)"; fails=0
ok() { echo "ok    $*"; }
bad() { echo "FAIL  $*"; fails=$((fails + 1)); }
zip="$in/earthbound-beginnings-$version-linux-x64.zip"; image="$in/earthbound-beginnings-$version-linux-x86_64.AppImage"
launcher="EarthBound Beginnings Launcher"
. /etc/os-release; echo "== $PRETTY_NAME, $(ldd --version 2>&1 | head -1)"
unset APPIMAGE APPDIR XDG_DATA_HOME RECOMPLAUNCHER RECOMPLAUNCHER_DATA
export HOME="$work/home" SDL_AUDIODRIVER=dummy LIBGL_ALWAYS_SOFTWARE=1; mkdir -p "$HOME"

for f in "$image" "$zip"; do ( cd "$in" && sha256sum -c "$(basename "$f").sha256" >/dev/null ) && ok "checksum of $(basename "$f")" || bad "checksum of $(basename "$f")"; done
mkdir "$work/My Games"; ( cd "$work/My Games" && unzip -q "$zip" ); folder="$work/My Games/earthbound-beginnings-$version-linux-x64"
cp "$image" "$work/game.AppImage"; chmod +x "$work/game.AppImage"
( cd "$work" && ./game.AppImage --appimage-extract >/dev/null ) && ok "the AppImage unpacks" || bad "the AppImage does not unpack"
root="$work/squashfs-root"; [ -d "$root" ] || root="$work/AppDir"

for f in EarthBoundBeginningsSNESRecomp EarthBoundBeginningsReduxSNESRecomp libSDL3.so.0; do
  missing="$(ldd "$folder/$f" | grep 'not found')"; [ -z "$missing" ] && ok "$f finds its libraries" || bad "$f: $missing"
done

# Each game with an empty file in the ROM's place: it says that this is not its ROM, then opens its window and runs 120 frames
# of nothing. That is the real program with its real renderer, without a byte of the game.
empty() { head -c "$1" /dev/zero > "$work/empty.sfc"; }
play() {   # name, what it must say, command...
  local name="$1" title="$2"; shift 2
  local said code; said="$(cd / && timeout 120 "$@" --rom "$work/empty.sfc" --unpaced --exit-at-frame 120 2>&1)"; code=$?
  if [ $code = 0 ] && grep -qF "$title $version" <<< "$said" && grep -q 'ROM not recognized' <<< "$said" && grep -q 'renderer initialized' <<< "$said"
  then ok "$name: opens its window and runs ($(grep -o 'renderer initialized.*' <<< "$said" | head -1))"
  else bad "$name: exit $code"; tail -n 30 <<< "$said" | sed 's/^/      /'; fi
}
empty 4194304
# As a program that is an AppImage itself starts it: what that one's names point to is not ours.
mkdir "$work/other"; APPIMAGE="$work/other/other.AppImage" APPDIR="$work/other" play "EBBR 1.2 from the zip" "EarthBound Beginnings remake (EBBR) 1.2" "$folder/EarthBoundBeginningsSNESRecomp"
[ -f "$folder/config.ini" ] && [ -z "$(ls -A "$work/other")" ] && ok "the zip's game keeps its files in its own folder" || bad "no config.ini in $folder"
play "EBBR 1.2 from the AppImage" "EarthBound Beginnings remake (EBBR) 1.2" "$work/game.AppImage" --appimage-extract-and-run --ebbr
home="$HOME/.local/share/earthbound-beginnings-recomp"
[ -f "$home/config.ini" ] && [ "$(cat "$home/VERSION")" = "$version" ] && ok "the AppImage keeps its files in the player's data folder" || bad "nothing in $home"
empty 6291456
play "Redux from the zip" "EarthBound Beginnings Redux" "$folder/EarthBoundBeginningsReduxSNESRecomp"

# RecompLauncher's way: the unpacked AppImage, and one folder for everything the player has.
export HOME="$work/other home"; mkdir -p "$HOME" "$work/data"; before="$(cd "$root" && find . | sort | sha256sum)"
RECOMPLAUNCHER=1 RECOMPLAUNCHER_DATA="$work/data" play "Redux in RecompLauncher" "EarthBound Beginnings Redux" "$root/AppRun" --redux

# The launcher: its window opens and stays.
show() {   # name, command...
  local name="$1"; shift
  "$@" > "$work/$name.log" 2>&1 & local pid=$!
  for _ in $(seq 40); do sleep 1; ids="$(xdotool search --onlyvisible --name 'EarthBound Beginnings' 2>/dev/null)"; [ -n "$ids" ] && break; kill -0 $pid 2>/dev/null || break; done
  sleep 6
  import -window root "$out/$ID-$name.png" 2>/dev/null || magick import -window root "$out/$ID-$name.png"
  if kill -0 $pid 2>/dev/null && [ -n "$ids" ]; then ok "the launcher opens ($name)"; else bad "the launcher does not open ($name)"; sed 's/^/      /' "$work/$name.log" | head -40; fi
  pkill -P $pid 2>/dev/null; kill $pid 2>/dev/null; wait $pid 2>/dev/null; pkill -f "$launcher" 2>/dev/null; sleep 1
}
RECOMPLAUNCHER=1 RECOMPLAUNCHER_DATA="$work/data" show recomplauncher "$root/AppRun" --rom "$work/empty.sfc"
[ -f "$work/data/config.ini" ] && [ -z "$(find "$HOME" -path '*earthbound*' -print -quit)" ] && [ "$before" = "$(cd "$root" && find . | sort | sha256sum)" ] \
  && ok "in RecompLauncher everything is in the folder it named" || { bad "in RecompLauncher something is elsewhere"; find "$HOME" "$work/data" | head -20; }
export HOME="$work/home"
show zip "$folder/$launcher"
show appimage "$work/game.AppImage" --appimage-extract-and-run
echo "== $fails failed"; [ $fails = 0 ]

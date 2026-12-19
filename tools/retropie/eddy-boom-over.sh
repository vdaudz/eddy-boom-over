#!/usr/bin/env bash
# RetroPie "port" launcher. Copy the exported linux-arm64 folder to
# /home/pi/RetroPie/roms/ports/eddy-boom-over/ and this script to
# /home/pi/RetroPie/roms/ports/eddy-boom-over.sh, then restart EmulationStation.
# Quit in game: hold Select + Start for 1 second.
DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
GAME_DIR="${DIR}/eddy-boom-over"
[ -x "${DIR}/EddyBoomOver.arm64" ] && GAME_DIR="${DIR}"
cd "${GAME_DIR}" || exit 1
exec ./EddyBoomOver.arm64 --fullscreen --rendering-driver opengl3 "$@"

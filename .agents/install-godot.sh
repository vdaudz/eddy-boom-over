#!/usr/bin/env bash
set -euo pipefail

GODOT_VERSION="4.6.2"
GODOT_DIR="$HOME/godot"
BIN_DIR="$HOME/.local/bin"
ARCHIVE_NAME="Godot_v${GODOT_VERSION}-stable_mono_linux_x86_64"
BIN_PATH="$GODOT_DIR/${ARCHIVE_NAME}/Godot_v${GODOT_VERSION}-stable_mono_linux.x86_64"

if [ ! -x "$BIN_PATH" ]; then
  echo "[env-setup] Téléchargement de Godot ${GODOT_VERSION} .NET (Linux x86_64)…"
  mkdir -p "$GODOT_DIR"
  TMP_ZIP="$(mktemp /tmp/godot-XXXXXX.zip)"
  trap 'rm -f "$TMP_ZIP"' EXIT
  curl -fsSL -o "$TMP_ZIP" \
    "https://github.com/godotengine/godot/releases/download/${GODOT_VERSION}-stable/${ARCHIVE_NAME}.zip"
  unzip -oq "$TMP_ZIP" -d "$GODOT_DIR"
  rm -f "$TMP_ZIP"
  trap - EXIT
else
  echo "[env-setup] Godot ${GODOT_VERSION} .NET déjà présent : $BIN_PATH"
fi

if ! ldconfig -p 2>/dev/null | grep -q 'libfontconfig'; then
  echo "[env-setup] Installation de libfontconfig1…"
  DEBIAN_FRONTEND=noninteractive sudo apt-get update -qq
  DEBIAN_FRONTEND=noninteractive sudo apt-get install -y -qq libfontconfig1
fi

mkdir -p "$BIN_DIR"
ln -sfn "$BIN_PATH" "$BIN_DIR/godot"

sed -i '/case \$- in/,/esac/d' "$HOME/.bashrc" 2>/dev/null || true
grep -qxF 'export PATH="$HOME/.local/bin:$PATH"' "$HOME/.bashrc" \
  || echo 'export PATH="$HOME/.local/bin:$PATH"' >> "$HOME/.bashrc"

"$BIN_DIR/godot" --version

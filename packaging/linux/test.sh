#!/usr/bin/env bash
# Installs, upgrades and uninstalls a build for real, under a separate name. Usage: test.sh <archive>
set -euo pipefail

archive=$(realpath "$1")
here=$(cd "$(dirname "$0")" && pwd)
port=5973
home=$(mktemp -d)
export PTB_INSTALL_DIR="$home/bot folder" PTB_SERVICE_NAME=penguintwitchbot-test
trap '"$here/install.sh" --uninstall --delete-data || true; rm -rf "${home:?}"' EXIT

check() { if "${@:2}"; then echo "ok: $1"; else echo "FAILED: $1"; journalctl --user -u "$PTB_SERVICE_NAME" -n 50 --no-pager || true; exit 1; fi; }
setup_answers() {
  for _ in $(seq 60); do
    if curl -fsS "http://localhost:$port/api/setup/state" 2>/dev/null | grep -q '"authorized":true'; then return 0; fi
    sleep 1
  done
  return 1
}

mkdir -p "$PTB_INSTALL_DIR/wwwroot/audio"
tar -xzOf "$archive" ./appsettings.json | sed "s/:5000/:$port/" >"$PTB_INSTALL_DIR/appsettings.json"
echo mine >"$PTB_INSTALL_DIR/wwwroot/audio/AngryScottish.mp3"

"$here/install.sh" --file "$archive"
check "setup opens after installing" setup_answers
check "existing settings are kept" grep -q ":$port" "$PTB_INSTALL_DIR/appsettings.json"
check "existing media is kept" grep -q mine "$PTB_INSTALL_DIR/wwwroot/audio/AngryScottish.mp3"
check "the updater can run" test -x "$PTB_INSTALL_DIR/Updater/PenguinTwitchBot.Updater.Bootstrap"

mkdir -p "$PTB_INSTALL_DIR/Data" && echo data >"$PTB_INSTALL_DIR/Data/keep"
touch "$PTB_INSTALL_DIR/wwwroot/app/old-file.js"
"$here/install.sh" --file "$archive"
check "setup opens after upgrading" setup_answers
check "old dashboard files are removed" test ! -e "$PTB_INSTALL_DIR/wwwroot/app/old-file.js"

"$here/install.sh" --uninstall
check "the program is removed" test ! -e "$PTB_INSTALL_DIR/PenguinTwitchBot"
check "data is kept" test -e "$PTB_INSTALL_DIR/Data/keep"
check "the service is gone" test ! -e "$HOME/.config/systemd/user/$PTB_SERVICE_NAME.service"

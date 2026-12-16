#!/usr/bin/env bash
# Installs, upgrades or removes PenguinTwitchBot for the current user. Root is not needed.
set -euo pipefail

REPO="Psychoboy/PenguinTwitchBot"
INSTALL_DIR="${PTB_INSTALL_DIR:-${XDG_DATA_HOME:-$HOME/.local/share}/penguintwitchbot}"
SERVICE="${PTB_SERVICE_NAME:-penguintwitchbot}"
UNIT_DIR="${XDG_CONFIG_HOME:-$HOME/.config}/systemd/user"
UNIT_FILE="$UNIT_DIR/$SERVICE.service"
BIN_DIR="$HOME/.local/bin"
COMMAND="$BIN_DIR/$SERVICE"

# Holds the user's own files, so an upgrade only adds what is missing.
KEEP=(appsettings.json wwwroot/alerts wwwroot/audio wwwroot/gifs)

say() { printf '%s\n' "$*"; }
fail() { printf 'Error: %s\n' "$*" >&2; exit 1; }

usage() {
  cat <<USAGE
Usage: install.sh [options]

  (no options)         Install the latest release, or upgrade to it
  --version <tag>      Install a specific release, such as v0.5.0
  --preview            Install the newest release, including previews
  --file <archive>     Install from an archive you already downloaded
  --uninstall          Remove the bot but keep its settings and data
  --delete-data        With --uninstall: also delete settings and data
  --help               Show this help
USAGE
}

has_systemd() { command -v systemctl >/dev/null && systemctl --user show-environment >/dev/null 2>&1; }

uninstall() {
  local delete_data=$1
  if has_systemd; then
    systemctl --user disable --now "$SERVICE.service" >/dev/null 2>&1 || true
  fi
  rm -f "${UNIT_FILE:?}" "${COMMAND:?}"
  if has_systemd; then systemctl --user daemon-reload; fi

  if [ ! -d "$INSTALL_DIR" ]; then
    say "PenguinTwitchBot is not installed in $INSTALL_DIR."
  elif [ ! -e "$INSTALL_DIR/installed-by-script" ]; then
    say "$INSTALL_DIR was not created by this script, so nothing there was deleted."
  elif [ "$delete_data" = true ]; then
    rm -rf "${INSTALL_DIR:?}"
    say "Removed PenguinTwitchBot and all of its data."
  else
    local item
    for item in PenguinTwitchBot PenguinTwitchBot.pdb PenguinTwitchBot.staticwebassets.endpoints.json installed-files.json Updater Language/english voices \
      wwwroot/app wwwroot/help wwwroot/js wwwroot/css wwwroot/extension; do
      rm -rf "${INSTALL_DIR:?}/${item:?}"
    done
    say "Removed PenguinTwitchBot. Your settings and data are still in $INSTALL_DIR."
  fi
}

detect_arch() {
  [ "$(uname -s)" = Linux ] || fail "this script is for Linux. Other downloads: https://github.com/$REPO/releases/latest"
  case "$(uname -m)" in
    x86_64 | amd64) echo x64 ;;
    aarch64 | arm64) echo arm64 ;;
    *) fail "the bot needs a 64-bit x86 or ARM system; this one is $(uname -m)." ;;
  esac
}

check_system() {
  local tool libraries libc
  for tool in curl tar sha256sum; do
    command -v "$tool" >/dev/null || fail "'$tool' is missing. Install it with your package manager and run this again."
  done
  libc=$(ldd --version 2>&1 || true)
  if grep -qi musl <<<"$libc"; then
    fail "this system uses musl, which the Linux build does not support. Use the Docker image instead."
  fi
  libraries=$(ldconfig -p 2>/dev/null || /sbin/ldconfig -p 2>/dev/null || true)
  if [ -n "$libraries" ] && ! grep -q libicuuc <<<"$libraries"; then
    fail "the ICU library is missing. Install it and run this again: 'sudo apt install libicu-dev' (Debian, Ubuntu) or 'sudo dnf install libicu' (Fedora)."
  fi
  if ! command -v python3 >/dev/null; then
    say "Note: python3 is not installed. The bot needs it to download Twitch clips."
  fi
}

# Prints the release's JSON, one property per line.
fetch_release() {
  local path
  case "$1" in
    latest) path="releases/latest" ;;
    preview) path="releases?per_page=1" ;;
    *) path="releases/tags/$1" ;;
  esac
  curl -fsSL "https://api.github.com/repos/$REPO/$path" | sed 's/,[[:space:]]*"/,\n"/g'
}

download() {
  local release=$1 name=$2 target=$3 json url digest
  say "Finding the release..."
  json=$(fetch_release "$release") || fail "could not read the release from GitHub. Check your connection and the version, then try again."
  url=$(grep -o "\"browser_download_url\": *\"[^\"]*/$name\"" <<<"$json" | head -n1 | cut -d'"' -f4) || true
  digest=$(awk -v name="\"$name\"" '/"name":/ { found = index($0, name) } found && /"digest":/ { if (match($0, /sha256:[0-9a-f]+/)) { print substr($0, RSTART + 7, RLENGTH - 7); exit } }' <<<"$json")
  [ -n "$url" ] || fail "that release has no $name."
  [ -n "$digest" ] || fail "GitHub did not provide a checksum for $name."

  say "Downloading $url"
  curl -fL --progress-bar -o "$target" "$url"
  echo "$digest  $target" | sha256sum -c --quiet - || fail "the download is damaged. Run this again."
}

copy_files() {
  local staged=$1 item file
  for item in "${KEEP[@]}"; do
    [ -e "$INSTALL_DIR/$item" ] && [ -e "$staged/$item" ] || continue
    while IFS= read -r -d '' file; do
      if [ -e "$INSTALL_DIR/$file" ]; then rm -f "${staged:?}/${file:?}"; fi
    done < <(cd "$staged" && find "$item" -type f -print0)
  done
  mkdir -p "$INSTALL_DIR"
  rm -rf "${INSTALL_DIR:?}/wwwroot/app"
  cp -R "$staged/." "$INSTALL_DIR/"
  chmod +x "$INSTALL_DIR/PenguinTwitchBot" "$INSTALL_DIR/Updater/PenguinTwitchBot.Updater" "$INSTALL_DIR/Updater/PenguinTwitchBot.Updater.Bootstrap"
  : >"$INSTALL_DIR/installed-by-script"
}

write_service() {
  mkdir -p "$UNIT_DIR" "$BIN_DIR"
  cat >"$UNIT_FILE" <<UNIT
[Unit]
Description=PenguinTwitchBot

[Service]
Type=exec
WorkingDirectory=$INSTALL_DIR
ExecStart="$INSTALL_DIR/PenguinTwitchBot"
Environment=PTB_SYSTEMD_USER_UNIT=$SERVICE.service
Restart=on-failure
RestartSec=10
SuccessExitStatus=143
TimeoutStopSec=60

[Install]
WantedBy=default.target
UNIT

  cat >"$COMMAND" <<SCRIPT
#!/bin/sh
unit="$SERVICE.service"
case "\${1:-}" in
  start | stop | restart | status) exec systemctl --user "\$1" "\$unit" ;;
  logs) exec journalctl --user -u "\$unit" -n 100 -f ;;
  setup)
    systemctl --user set-environment PTB_SETUP=true
    systemctl --user restart "\$unit"
    systemctl --user unset-environment PTB_SETUP
    echo "Setup is open at http://localhost:5000" ;;
  *) echo "Usage: $SERVICE start | stop | restart | status | logs | setup"; exit 1 ;;
esac
SCRIPT
  chmod +x "$COMMAND"
}

main() {
  local release=latest archive="" action=install delete_data=false
  while [ $# -gt 0 ]; do
    case "$1" in
      --version) [ $# -ge 2 ] || fail "--version needs a release, such as v0.5.0."; release=$2; shift ;;
      --preview) release=preview ;;
      --file) [ $# -ge 2 ] || fail "--file needs the path of an archive."; archive=$2; shift ;;
      --uninstall) action=uninstall ;;
      --delete-data) delete_data=true ;;
      -h | --help) usage; exit 0 ;;
      *) usage >&2; fail "unknown option: $1" ;;
    esac
    shift
  done

  if [ "$(id -u)" = 0 ] && [ -n "${SUDO_USER:-}" ]; then
    fail "run this without sudo, as the user the bot should run as."
  fi
  case "${INSTALL_DIR%/}" in
    "" | "${HOME%/}") fail "PTB_INSTALL_DIR must be a folder of its own." ;;
    /*) ;;
    *) fail "PTB_INSTALL_DIR must be a full path." ;;
  esac
  if [ "$action" = uninstall ]; then uninstall "$delete_data"; exit 0; fi
  [ "$delete_data" = false ] || fail "--delete-data only works together with --uninstall."

  local arch
  arch=$(detect_arch)
  check_system

  if [ ! -e "$INSTALL_DIR/appsettings.json" ] && (exec 3<>/dev/tcp/127.0.0.1/5000) 2>/dev/null; then
    fail "something is already using port 5000. If it is a PenguinTwitchBot you unpacked yourself, this script would add a second, empty bot. To update it instead, see https://psychoboy.github.io/PenguinTwitchBot/running/updating. Otherwise, stop what is using the port and run this again."
  fi

  # Next to the install folder rather than in /tmp, which can be too small for this.
  mkdir -p "$(dirname "$INSTALL_DIR")"
  WORK=$(mktemp -d "$(dirname "$INSTALL_DIR")/.penguintwitchbot-install.XXXXXX")
  trap 'rm -rf "${WORK:?}"' EXIT
  if [ -z "$archive" ]; then
    archive="$WORK/download.tar.gz"
    download "$release" "PenguinTwitchBot-Linux-$arch.tar.gz" "$archive"
  fi
  mkdir "$WORK/files"
  tar -xzf "$archive" -C "$WORK/files"
  [ -f "$WORK/files/PenguinTwitchBot" ] || fail "$archive is not a PenguinTwitchBot Linux package."

  local systemd=false upgrade=false
  if has_systemd; then systemd=true; fi
  if [ -e "$INSTALL_DIR/PenguinTwitchBot" ]; then upgrade=true; fi

  if [ "$systemd" = true ]; then systemctl --user stop "$SERVICE.service" 2>/dev/null || true; fi
  say "Installing to $INSTALL_DIR"
  copy_files "$WORK/files"

  if [ "$systemd" = false ]; then
    say ""
    say "Installed. This system has no systemd user session, so start the bot yourself:"
    say "  \"$INSTALL_DIR/PenguinTwitchBot\""
    exit 0
  fi

  write_service
  systemctl --user daemon-reload
  systemctl --user enable --quiet "$SERVICE.service"
  systemctl --user restart "$SERVICE.service"

  say ""
  if [ "$upgrade" = true ]; then
    say "PenguinTwitchBot is upgraded and running."
  else
    say "PenguinTwitchBot is running. Open http://localhost:5000 to set it up."
    say "On a remote server, run this on your own computer first, then open that same address there:"
    say "  ssh -L 5000:localhost:5000 $(id -un)@$(uname -n)"
  fi
  say ""
  say "Manage it with: $COMMAND start | stop | restart | status | logs | setup"
  if [ "$(loginctl show-user "$(id -un)" -p Linger --value 2>/dev/null)" != yes ] && ! loginctl --no-ask-password enable-linger >/dev/null 2>&1; then
    say ""
    say "The bot stops when you log out. To keep it running and start it at boot, run:"
    say "  sudo loginctl enable-linger $(id -un)"
  fi
}

# Everything is in functions so that a download cut short does nothing.
main "$@"

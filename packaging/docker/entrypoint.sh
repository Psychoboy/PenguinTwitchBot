#!/bin/sh
# The bot keeps settings, data and media in the folder it starts in, so everything runs from the /data volume.
# Each start refreshes the program's own files there and leaves the user's alone, like the updater does elsewhere.
set -eu
APP="${PTB_APP_DIR:-/app}"
DATA="${PTB_DATA_DIR:-/data}"

if [ "$(id -u)" = 0 ] && [ "${PUID:-1000}" != 0 ]; then
  owner="${PUID:-1000}:${PGID:-1000}"
  mkdir -p "$DATA"
  [ "$(stat -c %u:%g "$DATA")" = "$owner" ] || chown -R "$owner" "$DATA"
  exec setpriv --reuid "${owner%:*}" --regid "${owner#*:}" --clear-groups "$0" "$@"
fi

export HOME="$DATA"
cd "$DATA"
mkdir -p Data/emote-cache Logs Playlists Language/custom wwwroot/audio wwwroot/gifs

[ -e appsettings.json ] || cp "$APP/appsettings.json" .
for folder in audio gifs; do
  for file in "$APP/wwwroot/$folder"/*; do
    [ ! -f "$file" ] || [ -e "wwwroot/$folder/${file##*/}" ] || cp "$file" "wwwroot/$folder/"
  done
done

rm -rf "${DATA:?}/wwwroot/app" "${DATA:?}/Language/english"
for item in "$APP/wwwroot"/*; do
  case "${item##*/}" in
    audio | gifs) ;;
    *) cp -R "$item" wwwroot/ ;;
  esac
done
cp -R "$APP/Language/english" Language/
ln -sfn "$APP/voices" voices

exec dotnet "$APP/PenguinTwitchBot.dll" "$@"

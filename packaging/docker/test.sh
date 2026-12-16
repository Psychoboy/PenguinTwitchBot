#!/usr/bin/env bash
# Checks that an image starts setup and that its data outlives the container. Usage: test.sh <image>
set -euo pipefail

image=$1
name=ptb-test-$$
trap 'docker rm -f "$name" >/dev/null 2>&1 || true; docker volume rm "$name" >/dev/null 2>&1 || true' EXIT

start() {
  docker run -d --name "$name" -p 5973:5000 -v "$name:/data" "$image" >/dev/null
  for _ in $(seq 60); do
    # The request comes from outside the container, so setup must ask for the code.
    if curl -fsS http://localhost:5973/api/setup/state 2>/dev/null | grep -q '"authorized":false'; then
      curl -fsS http://localhost:5973/ | grep -q '<div id="root"'
      return 0
    fi
    sleep 1
  done
  echo "FAILED: setup did not open"
  docker logs "$name"
  return 1
}

start
docker exec "$name" sh -c 'touch /app/Data/database /app/Logs/log && echo mine > /data/wwwroot/audio/mine.mp3 && sed -i "s/Penguin Twitch Bot/My Bot/" /data/appsettings.json && touch /data/wwwroot/app/old-file.js'
docker logs "$name" 2>&1 | grep -q 'setup code'
test "$(docker exec "$name" stat -c %u /proc/1)" = 1000

docker rm -f "$name" >/dev/null
start
docker exec "$name" sh -c 'test -e /data/Data/database && test -e /data/Logs/log && grep -q mine /data/wwwroot/audio/mine.mp3 && grep -q "My Bot" /data/appsettings.json && test ! -e /data/wwwroot/app/old-file.js'
echo "ok: setup opens, and data survives a new container"

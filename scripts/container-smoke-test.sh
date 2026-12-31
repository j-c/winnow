#!/usr/bin/env bash
# Builds the image and checks what a deployer relies on: the health check, a non-root user, the yt-dlp version in the
# log, the labels, the helper commands, that the search works there, and that neither a secret value nor what is searched for
# reaches the logs. Needs Docker; uses no network at run time.
#   scripts/container-smoke-test.sh            # builds winnow:smoke
#   IMAGE=ghcr.io/j-c/winnow:latest SKIP_BUILD=1 scripts/container-smoke-test.sh
set -euo pipefail

cd "$(dirname "$0")/.."
IMAGE="${IMAGE:-winnow:smoke}"
NAME="winnow-smoke-$$"
SECRETS="$(mktemp -d)"
SENTINEL="smoke-SECRET-$(date +%s)-$RANDOM"
failures=0

cleanup() {
  docker rm -f "$NAME" >/dev/null 2>&1 || true
  docker image rm "$NAME:v9.8.7" >/dev/null 2>&1 || true
  rm -rf "$SECRETS"
}
trap cleanup EXIT

check() { # check <description> <command...>
  local description="$1"; shift
  if "$@" >/dev/null 2>&1; then
    echo "PASS  $description"
  else
    echo "FAIL  $description"
    failures=$((failures + 1))
  fi
}

if [ -z "${SKIP_BUILD:-}" ]; then
  IMAGE="$IMAGE" scripts/build-image.sh
fi

# The only secret: a dummy provider key, delivered the way Swarm does it (a file named after the setting).
printf '%s' "$SENTINEL" > "$SECRETS/Llm__Providers__main__ApiKey"
chmod 755 "$SECRETS"   # the container runs as a non-root user that must be able to read it
chmod 644 "$SECRETS/Llm__Providers__main__ApiKey"

docker run -d --name "$NAME" \
  -v "$SECRETS:/run/secrets:ro" \
  -e Auth__Mode=none \
  -e Llm__Providers__main__Type=openai-compatible \
  -e Llm__Providers__main__BaseUrl=http://llm.invalid/v1 \
  -e Llm__Tasks__gist__Provider=main \
  -e Llm__Tasks__gist__Model=smoke-model \
  -e Llm__Tasks__gist__InputTokenLimit=100000 \
  "$IMAGE" >/dev/null

healthy() {
  for _ in $(seq 1 60); do
    if docker exec "$NAME" curl -fsS http://localhost:8080/healthz 2>/dev/null | grep -q '"status":"healthy"'; then return 0; fi
    sleep 1
  done
  return 1
}

check "/healthz answers {\"status\":\"healthy\"}" healthy
check "the process does not run as root" test "$(docker exec "$NAME" id -u)" != "0"
check "the image's own health check reports healthy" bash -c "for _ in \$(seq 1 40); do [ \"\$(docker inspect -f '{{.State.Health.Status}}' $NAME)\" = healthy ] && exit 0; sleep 2; done; exit 1"
check "the yt-dlp version is in the log" bash -c "docker logs $NAME 2>&1 | grep -q 'yt-dlp version'"
check "the log warns that authentication is off" bash -c "docker logs $NAME 2>&1 | grep -q \"Auth:Mode is 'none'\\|Auth:Mode is \\\\\\\\u0027none\""
check "the secret value is not in the log" bash -c "! docker logs $NAME 2>&1 | grep -q '$SENTINEL'"
check "the data volume is writable by the app user" docker exec "$NAME" sh -c 'touch /data/.probe && rm /data/.probe'
check "generate-key prints a base64 key" bash -c "docker run --rm '$IMAGE' generate-key | grep -Eq '^[A-Za-z0-9+/]{43}=\$'"
check "hash-password prints a hash" bash -c "printf 'pw\npw\n' | docker run --rm -i '$IMAGE' hash-password | grep -Eq '^AQAAAA'"
check "the secret value is not in the container's environment" bash -c "! docker inspect -f '{{.Config.Env}}' $NAME | grep -q '$SENTINEL'"

# Accents and writings without spaces depend on the data for languages that the image has or lacks.
WORD="zeppelin$RANDOM"
search() { docker exec "$NAME" curl -fsS -H 'Content-Type: application/json' -d "{\"words\":\"$1\"}" http://localhost:8080/api/v1/items/search; }
check "a search in the empty library finds nothing" grep -q '"found":{"exact":0,"similar":0}' <<< "$(search "Crème $WORD 料理")"
check "what is searched for is not in the log" bash -c "! docker logs $NAME 2>&1 | grep -qi '$WORD'"

page="$(docker exec "$NAME" curl -fsS http://localhost:8080/ || true)"
served() { docker exec "$NAME" curl -fsS -o /dev/null -w '%{content_type}' "http://localhost:8080$1"; }
script="$(grep -oE '/assets/[^"]+\.js' <<< "$page" | head -n 1)"
styles="$(grep -oE '/assets/[^"]+\.css' <<< "$page" | head -n 1)"
check "the page of the web interface is served" grep -q '<div id="app">' <<< "$page"
check "its script is served" test "$(served "$script")" = text/javascript
check "its styles are served" test "$(served "$styles")" = text/css
check "the image has the licences of the packages in the page" bash -c "docker exec $NAME grep -q 'MIT' /app/wwwroot/licenses.txt"
check "the description for installing is served" test "$(served /manifest.webmanifest)" = application/manifest+json
check "the browser button can be downloaded" test "$(served /add-to-winnow.zip)" = application/zip
check "every file of the browser button is in the download" bash -c "docker exec $NAME curl -fsS http://localhost:8080/add-to-winnow.zip | python3 -c 'import io,os,sys,zipfile; sys.exit(sorted(zipfile.ZipFile(io.BytesIO(sys.stdin.buffer.read())).namelist()) != sorted(os.listdir(\"ui/extension\")))'"
check "Node is not in the image" bash -c "! docker exec $NAME sh -c 'command -v node'"

label() { docker image inspect -f "{{index .Config.Labels \"$1\"}}" "$IMAGE"; }
check "the image is for linux/amd64" test "$(docker image inspect -f '{{.Os}}/{{.Architecture}}' "$IMAGE")" = linux/amd64
check "a label names the source commit" bash -c "[[ '$(label org.opencontainers.image.revision)' =~ ^[0-9a-f]{40}\$ ]]"
check "the yt-dlp label matches the program" test "$(label io.github.yt-dlp.version)" = "$(docker exec "$NAME" yt-dlp --version)"
check "Winnow knows its commit" bash -c "docker exec $NAME curl -fsS http://localhost:8080/api/v1/session | grep -q '\"commit\":\"$(label org.opencontainers.image.revision)\"'"

# As publish_image.py does it for a version tag.
check "a version can be written into the image" docker buildx build --load --provenance=false --sbom=false \
  --build-arg "IMAGE=$IMAGE" --build-arg VERSION=v9.8.7 -t "$NAME:v9.8.7" scripts/ci/version
layers() { docker image inspect -f '{{json .RootFS.Layers}}' "$1"; }
check "that changes no file" test "$(layers "$IMAGE")" = "$(layers "$NAME:v9.8.7")"
check "Winnow is told its version" test "$(docker run --rm --entrypoint printenv "$NAME:v9.8.7" WINNOW_VERSION)" = v9.8.7

if [ "$failures" -gt 0 ]; then
  echo "$failures check(s) failed. Container log:" >&2
  docker logs "$NAME" 2>&1 | tail -40 >&2
  exit 1
fi
echo "All checks passed."

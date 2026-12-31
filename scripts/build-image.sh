#!/usr/bin/env bash
# Builds the container image the way it is published: amd64 only, on the current base image, with labels that name the
# source commit and the yt-dlp version. Winnow is told the commit too, and shows it in its settings. The only way the project
# builds images, locally and in CI.
#   scripts/build-image.sh                     # builds winnow:dev
#   IMAGE=winnow:smoke scripts/build-image.sh
set -euo pipefail

cd "$(dirname "$0")/.."
IMAGE="${IMAGE:-winnow:dev}"
commit="$(git rev-parse HEAD)"
ytdlp="$(sed -n 's/^ARG YTDLP_VERSION=//p' Dockerfile)"
if [ -z "$ytdlp" ]; then
  echo "No 'ARG YTDLP_VERSION=' line in the Dockerfile" >&2
  exit 1
fi

labels=(
  --label "org.opencontainers.image.revision=$commit"
  --label "org.opencontainers.image.version=$commit"
  --label "org.opencontainers.image.created=$(date -u +%Y-%m-%dT%H:%M:%SZ)"
  --label "io.github.yt-dlp.version=$ytdlp"
)
if [ -n "${GITHUB_REPOSITORY:-}" ]; then
  labels+=(--label "org.opencontainers.image.source=${GITHUB_SERVER_URL:-https://github.com}/$GITHUB_REPOSITORY")
fi

# No provenance or SBOM entry: the registry would show them as a second, unknown platform.
docker buildx build --load --pull --platform linux/amd64 --provenance=false --sbom=false "${labels[@]}" \
  --build-arg "WINNOW_COMMIT=$commit" -t "$IMAGE" .
echo "Built $IMAGE from $commit with yt-dlp $ytdlp"

#!/usr/bin/env bash
# Looks for secrets in every commit up to the one checked out, with the rules in .gitleaks.toml. Needs Docker and the full
# history (in CI: fetch-depth 0). Findings are redacted, because CI logs are public.
set -euo pipefail

cd "$(dirname "$0")/.."
GITLEAKS="ghcr.io/gitleaks/gitleaks:v8.30.1@sha256:c00b6bd0aeb3071cbcb79009cb16a60dd9e0a7c60e2be9ab65d25e6bc8abbb7f"

if [ "$(git rev-parse --is-shallow-repository)" = true ]; then
  echo "This clone does not have the full history; a scan would miss commits." >&2
  exit 1
fi
log="$(mktemp)"
trap 'rm -f "$log"' EXIT
# The container's user does not own the files, so Git has to be told that the folder is safe.
docker run --rm -v "$PWD:/repo:ro" -e GIT_CONFIG_COUNT=1 -e GIT_CONFIG_KEY_0=safe.directory -e GIT_CONFIG_VALUE_0=/repo \
  "$GITLEAKS" git /repo --no-banner --redact --verbose --log-opts=HEAD 2>&1 | tee "$log"

# gitleaks also reports success when Git fails and it has read no commits, or only some.
if grep -q 'fatal:' "$log" || ! grep -Eq '(^|[^0-9])[1-9][0-9]* commits scanned' "$log"; then
  echo "The history was not scanned completely, so this does not count as clean." >&2
  exit 1
fi

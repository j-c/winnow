#!/usr/bin/env bash
# Builds the web interface in ui/, from exactly the packages in its lock file. Needs Node 26 with npm 11.10 or newer: an older npm
# does not know min-release-age and would skip the wait for new versions without a word.
#   scripts/build-ui.sh             # installs the packages when they changed, then builds
#   scripts/build-ui.sh --install   # only the packages
set -euo pipefail

cd "$(dirname "$0")/../ui"
NEEDED=11.10.0

have="$(npm --version 2>/dev/null || true)"
if [ -z "$have" ] || [ "$(printf '%s\n%s\n' "$NEEDED" "$have" | sort -V | head -n 1)" != "$NEEDED" ]; then
  echo "npm $NEEDED or newer is needed, found: ${have:-none}. It comes with Node 26." >&2
  exit 1
fi

# npm ci deletes and downloads everything, so it runs only when the lock file is not the one that was installed last.
installed="node_modules/.installed-lock"
if ! cmp -s package-lock.json "$installed"; then
  npm ci --no-audit --no-fund
  cp package-lock.json "$installed"
fi

if [ "${1:-}" != --install ]; then
  npm run build
fi

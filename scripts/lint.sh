#!/usr/bin/env bash
# Formatting, types and workflow checks, as CI does. Needs the .NET SDK, Node 26 and Docker.
set -uo pipefail

cd "$(dirname "$0")/.." || exit 1
ACTIONLINT="rhysd/actionlint:1.7.12@sha256:b1934ee5f1c509618f2508e6eb47ee0d3520686341fec936f3b79331f9315667"
result=0

dotnet format Winnow.sln --verify-no-changes || result=1
# The interface: the types that the API's contract gives, then the code against them, then its formatting.
(scripts/build-ui.sh --install && cd ui && npm run types && npm run check && npm run format:check) || result=1
# actionlint also runs shellcheck on the commands in the workflows; the second run checks the scripts themselves.
docker run --rm -v "$PWD:/repo:ro" -w /repo "$ACTIONLINT" -color || result=1
docker run --rm -v "$PWD:/repo:ro" -w /repo --entrypoint shellcheck "$ACTIONLINT" scripts/*.sh || result=1

exit "$result"

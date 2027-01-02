#!/usr/bin/env bash
# Runs every test that needs no paid key, as CI does, and ends with one report (in CI on the run's summary page). Fails when a test
# fails, when coverage is too low, and also when the PostgreSQL tests or a browser were skipped.
#   scripts/run-tests.sh             # everything
#   scripts/run-tests.sh code        # script tests, .NET tests with the coverage floor, tests of the interface without a browser
#   scripts/run-tests.sh browsers    # the browser tests, in Chromium, Firefox and WebKit; WINNOW_BROWSERS=webkit chooses fewer
# CI runs "code" and "browsers" for each engine in jobs of their own, and Firefox, the slowest, in two: WINNOW_BROWSER_PART=1 runs the
# folders of FIRST_PART below, and WINNOW_BROWSER_PART=2 everything else, so a new folder is never left out.
# Needs Node 26. "code" needs Docker or another PostgreSQL in WINNOW_TEST_POSTGRES (a disposable database), "browsers" Playwright's
# browsers:
#   docker run -d --rm --name winnow-pg -e POSTGRES_PASSWORD=pw -e POSTGRES_DB=winnow_test -p 55432:5432 postgres:17-alpine
#   export WINNOW_TEST_POSTGRES="Host=localhost;Port=55432;Database=winnow_test;Username=postgres;Password=pw"
set -uo pipefail

cd "$(dirname "$0")/.." || exit 1
part="${1:-all}"
case "$part" in all | code | browsers) ;; *)
  echo "Usage: $0 [code|browsers]" >&2
  exit 2
  ;;
esac
# About half of the time of the browser tests. Names of folders in tests/Winnow.E2E.Tests.
FIRST_PART=(Interface Search Settings)
filter=()
case "${WINNOW_BROWSER_PART:-}" in
  "") ;;
  1) filter=(--filter-namespace "${FIRST_PART[@]/#/Winnow.E2E.Tests.}") ;;
  2) filter=(--filter-not-namespace "${FIRST_PART[@]/#/Winnow.E2E.Tests.}") ;;
  *)
    echo "WINNOW_BROWSER_PART is 1, 2 or empty, not: $WINNOW_BROWSER_PART" >&2
    exit 2
    ;;
esac
result=0
report=()

echo "== Web interface"
scripts/build-ui.sh || exit 1

if [ "$part" != browsers ]; then
  echo "== Script tests"
  python3 -m unittest discover -s scripts/ci/tests -t scripts/ci || result=1

  echo "== .NET tests with coverage"
  scripts/coverage.sh || result=1

  echo "== Tests of the interface without a browser"
  (cd ui && npm run --silent test -- --reporter=default --reporter=junit --outputFile.junit=../TestResults/interface.xml) || result=1

  for project in tests/Winnow.*.Tests; do
    name="$(basename "$project")"
    [ "$name" = Winnow.E2E.Tests ] || report+=(--project "$name")
  done
  report+=(--coverage coverage/Summary.txt --floor "${COVERAGE_FLOOR:-90}" --interface TestResults/interface.xml)
fi

if [ "$part" != code ]; then
  echo "== Browser tests"
  dotnet test --project tests/Winnow.E2E.Tests --no-progress \
    --report-xunit-trx --report-xunit-trx-filename Winnow.E2E.Tests.trx --results-directory TestResults \
    "${filter[@]}" || result=1

  report+=(--project Winnow.E2E.Tests)
  IFS=, read -ra engines <<< "${WINNOW_BROWSERS:-chromium,firefox,webkit}"
  for engine in "${engines[@]}"; do
    report+=(--engine "$engine")
  done
fi

echo "== Report"
python3 scripts/ci/test_report.py --results TestResults "${report[@]}" || result=1

exit "$result"

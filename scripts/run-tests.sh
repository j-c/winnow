#!/usr/bin/env bash
# Runs every test that needs no paid key, as CI does, and ends with one report (in CI on the run's summary page). Fails when a test
# fails, when coverage is too low, and also when the PostgreSQL tests or a browser were skipped.
#   scripts/run-tests.sh             # everything
#   scripts/run-tests.sh quick       # for every day: the same tests, but browser tests in Chromium only, no coverage, and all side by side
#   scripts/run-tests.sh code        # script tests, .NET tests with the coverage floor, tests of the interface without a browser
#   scripts/run-tests.sh browsers    # the browser tests, in Chromium, Firefox and WebKit; WINNOW_BROWSERS=webkit chooses fewer
# CI runs "code" and "browsers" for each engine in jobs of their own, and Firefox, the slowest, in two: WINNOW_BROWSER_PART=1 runs the
# folders of FIRST_PART below, and WINNOW_BROWSER_PART=2 everything else, so a new folder is never left out. CI never runs "quick".
# Needs Node 26. All but "browsers" need Docker or another PostgreSQL in WINNOW_TEST_POSTGRES (a disposable database), all but "code"
# Playwright's browsers ("quick" only Chromium):
#   docker run -d --rm --name winnow-pg -e POSTGRES_PASSWORD=pw -e POSTGRES_DB=winnow_test -p 55432:5432 postgres:17-alpine
#   export WINNOW_TEST_POSTGRES="Host=localhost;Port=55432;Database=winnow_test;Username=postgres;Password=pw"
set -uo pipefail

cd "$(dirname "$0")/.." || exit 1
part="${1:-all}"
case "$part" in all | quick | code | browsers) ;; *)
  echo "Usage: $0 [quick|code|browsers]" >&2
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

# Everything that "quick" has running: the name of each part, by process id. What a part prints goes to a file.
declare -A parts=()
start() {
  local name="$1"
  shift
  "$@" > "$logs/$name.log" 2>&1 &
  parts[$!]="$name"
}

# Stops also what the parts started themselves, such as the tests that "dotnet test" runs.
# shellcheck disable=SC2317,SC2329 # the trap in quick calls it
stop() {
  trap - INT TERM
  local pid
  for pid in "${!parts[@]}"; do
    pkill -TERM -P "$pid"
    kill "$pid"
  done 2>/dev/null
  exit 130
}

quick() {
  local project name options pid
  logs="$(mktemp -d)"
  trap 'rm -rf "$logs"' EXIT
  trap stop INT TERM

  echo "== Build"
  dotnet build Winnow.sln --verbosity quiet || exit 1
  rm -rf TestResults # a part that does not finish must not be reported with the results of an earlier run

  echo "== All tests side by side, browser tests in $WINNOW_BROWSERS"
  start "Script tests" python3 -m unittest discover -s scripts/ci/tests -t scripts/ci
  start "Tests of the interface without a browser" \
    npm --prefix ui run --silent test -- --reporter=default --reporter=junit --outputFile.junit=../TestResults/interface.xml
  for project in tests/Winnow.*.Tests; do
    name="$(basename "$project")"
    options=(--filter-not-trait "Category=LiveLlm")
    # Tests in Chromium mostly wait, so more of them than the usual two for each processor core make use of it.
    [ "$name" != Winnow.E2E.Tests ] || options=(--max-threads 3x)
    start "$name" dotnet test --project "$project" --no-build --no-progress \
      --report-xunit-trx --report-xunit-trx-filename "$name.trx" --results-directory TestResults "${options[@]}"
    report+=(--project "$name")
  done
  report+=(--interface TestResults/interface.xml)

  while [ "${#parts[@]}" -gt 0 ]; do
    if wait -n -p pid "${!parts[@]}"; then
      echo "${parts[$pid]}: passed after $SECONDS s"
    else
      result=1
      echo "${parts[$pid]}: FAILED after $SECONDS s"
      cat "$logs/${parts[$pid]}.log"
    fi
    unset "parts[$pid]"
  done
}

if [ "$part" = quick ]; then
  export WINNOW_BROWSERS="${WINNOW_BROWSERS:-chromium}"
  if [ -z "${WINNOW_TEST_POSTGRES:-}" ]; then
    echo "The PostgreSQL tests need WINNOW_TEST_POSTGRES. The first lines of scripts/run-tests.sh show how to start a database and set it." >&2
    exit 1
  fi
fi

echo "== Web interface"
scripts/build-ui.sh || exit 1

[ "$part" != quick ] || quick

if [ "$part" = all ] || [ "$part" = code ]; then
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

if [ "$part" = all ] || [ "$part" = browsers ]; then
  echo "== Browser tests"
  dotnet test --project tests/Winnow.E2E.Tests --no-progress \
    --report-xunit-trx --report-xunit-trx-filename Winnow.E2E.Tests.trx --results-directory TestResults \
    "${filter[@]}" || result=1

  report+=(--project Winnow.E2E.Tests)
fi

if [ "$part" != code ]; then
  IFS=, read -ra engines <<< "${WINNOW_BROWSERS:-chromium,firefox,webkit}"
  for engine in "${engines[@]}"; do
    report+=(--engine "$engine")
  done
fi

echo "== Report"
python3 scripts/ci/test_report.py --results TestResults "${report[@]}" || result=1

exit "$result"

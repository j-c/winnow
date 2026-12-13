#!/usr/bin/env bash
# Runs every test that needs no paid key, as CI does: the script tests, the .NET tests with the coverage floor, and the browser
# tests. Ends with one report (in CI on the run's summary page). Fails when a test fails, when coverage is too low, and also when
# the PostgreSQL or browser tests were skipped.
# Needs Docker or another PostgreSQL in WINNOW_TEST_POSTGRES (a disposable database), and Playwright's Chromium:
#   docker run -d --rm --name winnow-pg -e POSTGRES_PASSWORD=pw -e POSTGRES_DB=winnow_test -p 55432:5432 postgres:17-alpine
#   export WINNOW_TEST_POSTGRES="Host=localhost;Port=55432;Database=winnow_test;Username=postgres;Password=pw"
set -uo pipefail

cd "$(dirname "$0")/.." || exit 1
result=0

echo "== Script tests"
python3 -m unittest discover -s scripts/ci/tests -t scripts/ci || result=1

echo "== .NET tests with coverage"
scripts/coverage.sh || result=1

echo "== Browser tests"
dotnet test --project tests/Winnow.E2E.Tests --no-progress \
  --report-xunit-trx --report-xunit-trx-filename Winnow.E2E.Tests.trx --results-directory TestResults || result=1

projects=()
for project in tests/Winnow.*.Tests; do
  projects+=(--project "$(basename "$project")")
done
echo "== Report"
python3 scripts/ci/test_report.py --results TestResults --coverage coverage/Summary.txt --floor "${COVERAGE_FLOOR:-90}" \
  "${projects[@]}" || result=1

exit "$result"

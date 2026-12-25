#!/usr/bin/env bash
# Runs the default test suite except the browser tests with coverage, merges the per-project reports, writes
# Cobertura + HTML + a text summary under ./coverage, and fails if line coverage of
# src/ is below the floor (default 90%). The floor is a safety net: before merge every
# uncovered line in coverage/Summary.txt (see coverage/html) must also be tested or
# excluded with [ExcludeFromCodeCoverage(Justification = "...")] and a matching entry
# in the plan's Complexity Tracking (constitution Principle V, research R13).
# Also writes one TestResults/<project>.trx per project. A failing project does not stop the others; the script fails at the end.
set -euo pipefail
cd "$(dirname "$0")/.."
FLOOR="${COVERAGE_FLOOR:-90}"

dotnet tool restore >/dev/null
rm -rf coverage TestResults
failed=()
# One run per test project, each with its own report file (a solution-wide run would overwrite one file).
for project in tests/Winnow.*.Tests; do
  name="$(basename "$project")"
  [ "$name" != Winnow.E2E.Tests ] || continue
  if ! dotnet test --project "$project" --no-progress --ignore-exit-code 8 \
    --coverage --coverage-settings coverage.settings.xml \
    --coverage-output-format cobertura --coverage-output "$name.cobertura.xml" \
    --report-xunit-trx --report-xunit-trx-filename "$name.trx" \
    --results-directory TestResults \
    --filter-not-trait "Category=LiveLlm"; then
    failed+=("$name")
  fi
done

dotnet reportgenerator \
  "-reports:TestResults/**/*.cobertura.xml" \
  "-targetdir:coverage" \
  "-reporttypes:Cobertura;Html;TextSummary" \
  "-assemblyfilters:+Winnow.Core;+Winnow.Infrastructure;+Winnow.Web" >/dev/null

cat coverage/Summary.txt
LINE=$(grep -oP 'Line coverage: \K[0-9.]+' coverage/Summary.txt | head -1)
echo "Line coverage: ${LINE}% (floor ${FLOOR}%)"
python3 - "$LINE" "$FLOOR" <<'PY'
import sys
line, floor = float(sys.argv[1]), float(sys.argv[2])
if line < floor:
    print(f"FAIL: line coverage {line}% is below the {floor}% floor", file=sys.stderr)
    sys.exit(1)
PY

if [ "${#failed[@]}" -gt 0 ]; then
  echo "FAIL: tests failed in ${failed[*]}" >&2
  exit 1
fi

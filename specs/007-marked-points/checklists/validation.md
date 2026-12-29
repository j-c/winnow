# Validation: Playing Only the Marked Points

What was gone through by hand or measured before the release, and what came out. Automated tests are not listed one by one.

## T001: before the first change (2026-12-29)

The unchanged code of the branch, which has only documents more than v0.6.1, on the same machine as everything below.

| Tests | Passed | Failed |
|---|---|---|
| Core | 647 | 0 |
| Infrastructure, with SQLite and PostgreSQL | 390, one skipped as always | 0 |
| Web | 488 | 0 |
| Interface (Vitest) | 319 | 0 |
| Browser tests in Chromium, Firefox and WebKit | 1,435 in all, in 75 minutes | 0 |

Line coverage of `src/` was 100%, and all checks of `scripts/lint.sh` passed.

## T027: the marked points and the switch (2026-12-29)

All browser tests of the marked points and of the player, in Chromium, Firefox and WebKit: 720 of 720 passed. None of the tests of 006 had to be
changed for the switch or the second row.

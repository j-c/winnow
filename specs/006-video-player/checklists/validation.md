# Validation: Video Player

What was gone through by hand or measured before the release, and what came out. Automated tests are not listed one by one.

## T001: before the first change (2026-12-28)

The unchanged code of the branch, which has only documents more than `main` after v0.5.0, on the same machine as everything below.

| Tests | Passed | Failed |
|---|---|---|
| Core | 640 | 0 |
| Infrastructure, with SQLite and PostgreSQL | 390, one skipped as always | 0 |
| Web | 479 | 0 |
| Interface (Vitest) | 139 | 0 |
| Browser tests in Chromium, Firefox and WebKit | 958 in all | 0 |

Line coverage of `src/` was 100%, and all checks of `scripts/lint.sh` passed.

## T028: playing in the layouts with columns (2026-12-28)

All browser tests, those of the player included, in Chromium, Firefox and WebKit: 1,125 of 1,129 passed. The other four were one test in four layouts
that waited for a "popup" after a middle click, which opens a tab that is none. With that corrected, all 48 tests of its class passed. The tests of the
code passed too (1,747, one skipped as always), with 100% line coverage of `src/`, and so did `scripts/lint.sh`.

The owner looked at pictures of a gist before and while it plays in all four layouts, and tried rows 1 to 3 of the
[quickstart](../quickstart.md#3-by-hand-with-youtubes-real-player-once-before-the-release) on a desktop with YouTube's real player. Nothing was to be
changed. On a very wide screen the picture before playing is larger than YouTube delivers it, and so a little soft. That stays, because nothing moves
when the player takes its place.

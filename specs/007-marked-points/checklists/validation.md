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

**The owner, with YouTube's real player** (2026-12-29), on a PC and a phone, with a freely licensed film whose four parts lie minutes apart, and an
invented gist: all four marked points played one after the other without a touch, and nothing about the time that the jumps take was found wanting.
The sandbox could not try such jumps.

Later the same day, with the finished feature: in Safari on a tablet it works as expected, and on the PC in full screen the marked points follow one
another as expected.

## T045: reading along (2026-12-29)

The owner read along in the transcript on the PC and on the phone, and both are good. So following the transcript on a phone stays (FR-023).

## What the owner found (2026-12-29)

| Found | What became of it |
|---|---|
| On the PC the buttons under the video stand in two lines, on the phone in one | One row in every column from 470 px ([research R4](../research.md#r4-the-strip-and-the-row-under-the-video)). Two only on a tablet held upright. The owner looked at it again on the PC: it is right |

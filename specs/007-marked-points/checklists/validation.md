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

## T053: everything together (2026-12-29)

| Checked | Result |
|---|---|
| Core, Infrastructure, Web, Interface (Vitest) | 647, 390 (one skipped as always), 488 and 427 passed. Line coverage of `src/` 100% |
| Browser tests, in two runs side by side | Chromium 638 of 638, Firefox 637, WebKit 635 |
| Tests that measure time, on their own | 11 of 11 |
| `lint.sh`, `secret-scan.sh`, `container-smoke-test.sh` | Passed |

What failed in the browsers, and what became of it:

- Three times it was the new test of the rows: twice it measured before the gist was there, and once it took a narrower margin in a button for words
  cut off. The test was corrected.
- Once in WebKit, `A_connection_that_only_looks_open_is_noticed_by_its_silence`, which has five seconds for something that takes time. It passed
  three times in a row afterwards. This feature does not touch what it tests.
- With the wider font of GitHub's machines, the switch overlapped the link by a pixel at 320 px, and by more with "10 of 12", then also with the
  usual font. That was a fault, and it is corrected.

After these changes, all tests that look at the rows passed again: 122 in each engine, and 37 with the wider font.

## T054: the minutes on the button (2026-12-29)

"Play the 4 marked points · 2 min": the four parts took 25.0, 25.0, 30.6 and 20.5 seconds, 1.7 minutes together (SC-003). Measured with the stand-in
for YouTube's player, which plays in real time and needs none to load.

## T055 and T056: the finished feature (2026-12-29)

The owner tried it as described above, got pictures of every layout in light and dark, and is happy with it. Of [quickstart §3](../quickstart.md),
rows 4 to 6 (moving the video with the player's own controls, double speed, another window) were not reported one by one; automated tests cover the
first two with the stand-in. No advertisement came (row 10).

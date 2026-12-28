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

## T035: the docked player on real devices (2026-12-28)

With YouTube's real player, rows 1, 2, 3 and 6 of the [quickstart](../quickstart.md#3-by-hand-with-youtubes-real-player-once-before-the-release), and
row 5 without turning.

| Device | What happened |
|---|---|
| Android phone | All of it worked. After full screen the gist was only about where it had been. The owner thinks that the browser's address bar comes back and pushes the page down, and does not want much work put into it |
| iPad, Safari | Rows 1 to 3 worked. It has the layout with columns, so nothing is docked there |

A window that was made larger and smaller again like that, also turned on its side in between, had the text at the same pixel afterwards in Chromium.
In WebKit one key point of four near the end of the gist stood 138 px lower after turning. "Beside the text" is not built yet, and T046 tests turning.

All browser tests in the three engines: 1,201 of 1,205 passed and two were skipped, which run in Chromium only and did so in its own run. The other two
were one test that measured the page before the transcript was there. With that corrected, all 69 tests of its class passed.

## T044 and T051: following, and turning (2026-12-28)

All browser tests of stories 1 to 4: 882 of 884 passed in Chromium and Firefox, and 441 of 444 in WebKit, where two are skipped. The three that failed
showed two mistakes in keeping the place, and both are corrected:

- In WebKit, on a phone, the page moved twice when a gist was made again and got longer: once by the browser and once by Winnow. Browsers do it no more.
- In Firefox, on a phone, the gist stood somewhere else when full screen was left again at once. Winnow took the browser's scroll for the owner's.

Afterwards 789 tests passed in the three engines: all of the player, and all in which the place in a gist or in the list is kept.

Turned on its side and back at six key points of a gist, a phone had the current one whole each time in all three engines, and still followed.

## T058: what cannot be played here (2026-12-28)

All 402 tests of the player ran in the three engines. 400 passed. The other two failed in Firefox, on its message that a connection was cut, while
containers were started on the same computer. That can be brought about at will, and in quiet the same tests passed.

At 320 px, with the wider font of GitHub's computers too, "Try again", "Watch on YouTube" and "Close player" stand in one row, and the hint takes two
lines beside the buttons.

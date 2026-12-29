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

## T071: v0.5.0, the new image, and v0.5.0 again (2026-12-28)

The published image of v0.5.0 made its database, which was filled with three invented gists. In it one was rated, one marked as watched, and a
description of the taste written. Then the new image ran on the same volume, where another was rated and marked, and then v0.5.0 again.

| What | Result |
|---|---|
| Tables | The same in both versions |
| List, gists, transcripts, ratings, description and export, compared after each change of the image | All there, and the same |
| One field that the answers of the new image have, and those of v0.5.0 do not: when a gist was made | Not from this feature. It came to `main` after v0.5.0, with the panel "About this gist" |
| Every gist opened in a browser, with the transcript | In all three, without an error in the browser or in Winnow's log |

`scripts/container-smoke-test.sh` passed all its checks on the new image.

## T072: YouTube's rules (2026-12-28)

"Required Minimum Functionality", the references of the player (both as of 2026-12-03) and the "Developer Policies" (2026-11-06) are those that
[research R12](../research.md#r12-youtubes-rules) read. The newest entry in the list of changes, of 2026-12-15, is about YouTube's logo, which Winnow
does not show.

## T070: everything together (2026-12-28)

| Tests | Passed | Failed |
|---|---|---|
| Core | 640 | 0 |
| Infrastructure, with SQLite and PostgreSQL | 390, one skipped as always | 0 |
| Web | 488 | 0 |
| Interface (Vitest) | 316 | 0 |
| Browser tests in WebKit | 463, two skipped, which run in Chromium only | 0 |
| Browser tests in Chromium and Firefox | 925 | 1 |

Line coverage of `src/` is 100%. `scripts/lint.sh`, `scripts/secret-scan.sh` and `scripts/container-smoke-test.sh` passed. The 183 browser tests of the
player, the sizes, the keyboard and the layouts passed in Chromium with the wider font of GitHub's computers too.

The one that failed was again about full screen in Firefox, and found a third mistake. While a video fills the screen, the page behind it has another
size, and Winnow brought the current key point into sight there, as after turning. Afterwards the gist stood up to 137 px further on. The test now
tries four key points, and failed every time before the correction. After it, the 195 tests that dock, follow and turn passed in the three engines.

GitHub then ran everything, and two tests failed in WebKit there:

- **The player with the keyboard alone, on a phone**: a mistake in Winnow. Whoever pressed Tab right after "Back to now" on a slow computer lost
  sight of what had the focus, because Winnow scrolled back ([R5](../research.md#r5-keeping-the-place)). A new test slows the page down on
  purpose. It failed in the three engines before the correction, and passes in them now.
- **Going on after a lost connection**: a mistake in the test. It cut the connection when it saw the title, which is known from the list before the
  gist itself has come. It waits for the gist now.

After that, the 822 browser tests of the player, the places, the columns, the keyboard and the connection passed in the three engines, and the 319 of the
interface (Vitest).

## T073: pictures of every state (2026-12-28)

The owner looked at pictures of the player playing, paused, waiting for a press, refused, closed after that, failed and without an answer, on a phone and
a laptop, in light and dark, and of it playing on a phone on its side, a tablet and a very wide screen. Nothing was to be changed.

## T074: the finished feature by hand (2026-12-28 and 29)

The owner tried the finished feature with YouTube's real player, by the rows of the
[quickstart](../quickstart.md#3-by-hand-with-youtubes-real-player-once-before-the-release):

| Rows | What happened |
|---|---|
| 4 to 9 | They worked: following and "Back to now", turning a phone, full screen and back, the end of a video, a refused video, the watched mark |
| 13 | The video pauses when the browser goes to the background. Winnow does not do that: nothing in it tells the player so. The spec leaves it to the browser and YouTube. So the video could not reach the next key point meanwhile, and the highlight after that is untried |

Rows 1 to 3 were tried after stories 1 and 2 (T028, T035), and row 12 is T072.

Row 10: the owner has used the published v0.6.0 in their own installation since, and reported nothing that did not work.

Not settled by this:

- **An advertisement (row 11)**: none has come in any trial, nor in use with v0.6.0. The owner will say so if one does, and what Winnow showed meanwhile.
- **The times of SC-002**: nobody measured them with a clock on the real devices. The owner reported no wait that was too long.
- **An iPhone**: not tried.

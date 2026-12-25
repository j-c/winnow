# Validation: Interface Rearchitecture

What was gone through by hand or measured before the release, and what came out. Automated tests are not listed one by one.

## T094: upgrade from 0.2.1 (2026-12-25)

The published image `ghcr.io/j-c/winnow:0.2.1` was filled through its own API with an invented library, stopped, and replaced by the new image on
the same volume (SQLite). A stand-in took the place of yt-dlp and of the model.

The library: a finished gist, a partial one of a long video, a failed video, a rated and watched gist, a deleted gist whose rating stayed, an own
description, and a finished check.

| Compared | Result |
|---|---|
| Migrations | None ran: the same five are recorded |
| Rows in every table | The same number |
| Everything the API tells about gists, transcripts, ratings, description, check and export | 4,697 values are the same, none is missing |
| Values that differ | Two, which differ at every request: the trace number of a "not found" answer and the time of the export |
| New in the answers | `total` and `tldr` for ratings ([api.md](../contracts/api.md)) |
| Addresses of FR-005, opened in a browser | All 11 show the same gist, rating, description or check as before; the sign-in page leads to the library, because no sign-in was set up |
| Back to 0.2.1 on the same volume afterwards | Works, and tells the same values |

PostgreSQL was not gone through by hand. The automated test of T088 starts from a database of 0.2.1 for both.

## Repeated tests

The tests of US3 (words, place, connection) and those that had failed now and then were run ten times in each engine, two processes at a time so
that the machine was busy. Only such a run shows what depends on timing.

| Run | Firefox | Chromium | WebKit |
|---|---|---|---|
| First | 40 of 40 | 35 of 40 | 37 of 40 |
| Second, after the corrections | 40 of 40 | 40 of 40 | 38 of 40 |

What the failures were:

| Seen | Cause | Done |
|---|---|---|
| WebKit: the place in the gist was lost (once) | Most likely Winnow: it held the top for some frames after a gist had opened, and threw back whoever scrolled in that time. Provoked on purpose, that happened in 21 of 30 tries; the failure itself was not seen again | Corrected in `ui/src/layout/place.ts`, with a test of the logic and one in every engine |
| Chromium: the layout did not change, or the line of an address was missing (5 runs) | Playwright: it writes down the page whenever an expectation is not met yet, and with a long transcript the page stands still for 5 to 11 seconds (research R16) | The tests wait in another way |
| WebKit: "Fetch API cannot load" and "EventSource cannot load … due to access control checks" (2 runs each time) | WebKit's words for a request that was cut off because the page was left. The full text of the second was not caught; that both come from the same place was read in WebKit's source | The tests ignore exactly these words, and only for Winnow's own address |

A complete run after that found one more, and looking for others of its kind another:

| Seen | Cause | Done |
|---|---|---|
| WebKit: a check that was started on another device was not shown (once) | Winnow: an answer that was on its way when the check started came last and undid it. A check that ended in that moment would have stayed "running" | Corrected in `ui/src/api/library.ts`, with tests of the logic |
| Provoked in all three engines: the description showed its old text again after saving. It was stored correctly | The same: an older answer came last | Corrected in `ui/src/api/taste.ts`, with a test in every engine |
| Firefox: a test of the export waited for a second reading (once) | The test: when the connection is there first, one reading is enough | The test waits for a reading that began after connecting |

After the second run the tests of words and connection were run 24 more times in WebKit, without a failure.

Then all 250 browser tests of an engine were run twice in all three engines, again two processes at a time: 1,499 of 1,500 passed.

| Seen | Cause | Done |
|---|---|---|
| WebKit: the list had moved by 338 px after a gist was chosen (once) | Playwright: it scrolls by itself before a click when its target still moved a moment ago, here because rows got their real height. Recorded in 5 of 240 provoked tries: always before the click, and never by Winnow | The two tests that compare a position note it when the pointer goes down. A list that moves on choosing still fails them |

The first run on GitHub, where each engine has its own job on a faster machine, showed more:

| Seen | Cause | Done |
|---|---|---|
| All engines: a row of the library was not where it had been (8 tests) | The helper that scrolls looked once and too early. A row gets its real height up to 3 frames after it came near the screen, and what is below it moves then. Recorded in all three engines | The helper goes on until the row rests at its place. A failure now says where the row stood |
| Firefox and WebKit: the test of the first visit had no data | It runs only in Chromium, and a test without data counts as failed. Here all engines had always run together | It is skipped with this reason where Chromium was not chosen |
| WebKit: a new video moved the library that was being read by 28 or 42 px (3 tests). Recorded in 27 of 28 tries | Winnow: after it had put the list back, a row that had left the screen fell back to its estimated height. The report of Winnow's own scrolling came first, and the shifted place counted as the one being read | Corrected in `ui/src/layout/place.ts`: what moved further than was scrolled is taken back. 0 of 28 tries afterwards. The helper of the tests now scrolls so that the old code fails here too |
| WebKit: the list went back to the top after it had been scrolled (once) | Winnow: it heard of the list's width only after the scrolling, and put a list without a place at the top | It measures before one can scroll, and another width alone never leads to the top. With a test in every engine |
| WebKit: the place was off by 3 px after several changes (once, while correcting this) | Winnow: browsers round where one has scrolled to, and each correction started from the rounded place | The exact place is kept. With a test of the logic |
| Chromium: the field with unsaved words was not on the screen after a change of layout (once, in a repeated run) | Winnow: it kept the distance to the upper edge, so in a lower window a field near the lower end was cut off or gone. In a test made for it, in all engines, every time | The field that is typed in stays in sight when the layout changes, also when nothing was scrolled before. With tests of the logic and in every engine |
| WebKit: a test of the sign-in was interrupted by another change of page (once) | The test: it ended the session while the gist was still loading, and Winnow led to the sign-in, as it should | The test leaves the page first |

## Final complete run

On 2026-12-25, before the first run on GitHub: `scripts/lint.sh`, `scripts/run-tests.sh` and `scripts/container-smoke-test.sh` all passed.

| Part | Result |
|---|---|
| Tests without a browser (.NET) | 1,283 passed, 1 skipped as allowed; line coverage 100 % |
| Logic of the interface (Vitest) | 116 passed |
| Browser tests in Chromium, Firefox and WebKit | 750 passed |
| Image | 18 of 18 checks passed |
| Secrets | None found, in the commits and in the files not committed yet |

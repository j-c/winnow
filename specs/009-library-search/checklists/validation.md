# Validation: Search and Filter the Library

What was checked while the feature was built, and what came out. No titles, words, tags or names of hosts of a real library are written here.

## Before the start (T001)

On 2026-12-31, on the commit that the branch starts from (1323454, "find the captions of a video with a wrong language").

| Check | Where | Result |
|---|---|---|
| `scripts/lint.sh` | Development sandbox | Passes |
| `scripts/run-tests.sh code`, with PostgreSQL | Development sandbox | Passes. Nothing failed before. One test is skipped on purpose, for a provider that always counts tokens |
| `scripts/run-tests.sh browsers` in Chromium, Firefox and WebKit | GitHub, for the same commit | Passes in all three. Not repeated in the sandbox: it was too busy for tests that wait for a browser |

The branch was moved to 244cb36 ("the settings show which version of Winnow is running") on the same day, and everything below was checked on that.

## Success criteria

Checked by tests that run with every change, with invented libraries. SC-001 is for the owner.

| Criterion | Where it is checked | Result |
|---|---|---|
| SC-001, a gist found within 15 seconds | By the owner, with their own library | Open (T077) |
| SC-002, 19 of 20 searches within a second, 2,000 gists | `SearchSpeedTests` on the server with both databases, `SpeedTests` in the three browsers | 20 of 20. The slowest took 424 ms, see "Speed" |
| SC-003, pairs of spellings | `spellings.json` | All find each other, in both directions |
| SC-004, words with one mistake | `mistyped.json` | All are found as similar, and none stands among the exact ones |
| SC-005, every combination | `EveryCombinationTests`: 288 combinations, compared with a second, simple way to decide | All the same: none missing, none twice, the numbers right |
| SC-006, ten gists one after the other | `US4_ComeBackTests`, in the four layouts | The search and the place stay |
| SC-007, gists from before the update | `SearchAfterUpdateTests`, with databases from v0.1.0 and v0.2.1, and with one from this version, which stores the same as v0.8.0 | All are found by a search for their title and for their TL;DR, and nothing is made again |
| SC-008, a small phone | `US1_RowTests` at 360 × 640 px | The list begins 49 px lower. With the filters open, a whole gist can be seen below them |
| SC-009, accessibility | `US6_AccessibilityTests`, with every state of the search, light and dark | No finding in the three browsers |

## What the checks found while it was built

Each of these was corrected, and has a test now.

| Found by | What was wrong |
|---|---|
| The accessibility check of every state | In the dark colours the marked word was light on yellow, with a contrast of 1.27 |
| The walk through every state at every width | The open tags closed when a tablet was turned. They stay open now |
| 20,000 random texts, comparing the search with the line under a row | "日本・料理" found "日本 料理", but the row did not say why |
| The comparison of the API with its contract | The contract had a name that the server does not have |
| Removing one thing after the other on a phone, with four gists | Right after typing, a press on "Filters" did nothing. The page got shorter when the field lost the focus, so the button was gone before the press was over |
| The walk through every state at every width, once, in Firefox | A press on a tag did nothing when an answer moved the tags between its two ends. It was the same in all three browsers, and is most likely with a slow connection and two tags chosen quickly |
| The first run on GitHub, in Chromium and WebKit | Whoever opened a gist on a phone and went back within the same frame found the list at its top. That is older than the search: the place was only known to be hidden once the browser had measured it, which it does once in each frame (`place.ts`, spec 004) |
| The same run, in Chromium | On a slow computer, the set-up page of the browser button could replace what was typed already by the address that it had kept, or by nothing (spec 008) |

Before the search became one row, three places of the interface were broken on purpose, to see that the tests notice: a phone's keyboard that is still
putting a word together, the place of a gist that is read while an answer comes, and the search directly under the bar. All three were noticed.

## What the owner said (T031)

On 2026-12-31, on a copy of the branch with 139 invented gists, before trying it with their own library:

- The search took too much room. It should be hidden until it is wanted, and its controls smaller.
- Then more precisely: a small box for words that is always there, with an option to show verdicts and tags.

The spec was corrected first (its "After the owner tried it"), then the interface (T081 to T085). One low row takes 49 px now; before, field, verdicts and
"Tags" took 121 px on a large screen, and on a phone the search was behind a button.

The owner then tried the new version on their phone: it feels fine there. That was still with the invented gists. Their own library, and the time that a
search takes them (SC-001), are part of T077. The owner decided to publish the version first, so that is still open.

## Speed (SC-002)

A library of 2,000 invented gists, in the development sandbox with two cores, built for debugging.

| Where | Measured | Result |
|---|---|---|
| Server, SQLite | 112 requests: gists with their lines, and tags; half of them right after a change | The slowest took 361 ms, for a pasted paragraph of 38 words. Without that, 161 ms |
| Server, PostgreSQL | The same | 374 ms, and 251 ms without the paragraph |
| Chromium | 20 searches, from the last letter or press to the rows, including the 150 ms that are waited for the next letter | 63 to 298 ms |
| Firefox | The same | 98 to 336 ms |
| WebKit | The same | 83 to 424 ms |

The index takes 13 MB for 2,000 gists of about 700 words each, and 45 MB for 10,000.

## The last checks (T076)

On 2026-12-31, in the development sandbox.

| Check | Result |
|---|---|
| `scripts/lint.sh` | Passes |
| `scripts/run-tests.sh code`, with PostgreSQL | 2,710 tests pass, and every line is covered. One is skipped on purpose, as before |
| `scripts/container-smoke-test.sh` | All 27 checks pass. One of them searches, and looks that the word is not in the log |
| `scripts/secret-scan.sh`, and the same rules for the changed files | Nothing found |
| All browser tests in Chromium, Firefox and WebKit | 2,610 tests, of which one failed, in Firefox. It had found the fault with the tags, see above |
| After that was corrected: all tests of the search, and those of the interface that go through it, in the three browsers | 495 tests pass. The one that had failed ran twice more in Firefox, and passed |

The other browser tests were not repeated after the correction, which is only in the tags to choose from. In Firefox and WebKit, 42 tests each are
skipped, because they are for Chromium only: the browser button, and loading with a slow connection. They pass there.

No migration was added.

The first run on GitHub found the last two faults in the table above. After they were corrected, the search tests also ran once in Chromium with every
answer 0.7 seconds late, and passed. All browser tests run again on GitHub before the merge.

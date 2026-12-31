# Quickstart & Validation: Search and Filter the Library

How to check that feature 009 works. Set-up is as in the quickstarts of [spec 001](../001-youtube-gist/quickstart.md) and
[spec 004](../004-interface-rearchitecture/quickstart.md). Rules, fields and states are in [contracts/](./contracts/) and
[data-model.md](./data-model.md).

## 1. What you need in addition

Nothing: no setting, no migration, no model.

## 2. Automated tests (no network, no live model)

```bash
scripts/build-ui.sh
scripts/run-tests.sh          # everything, all three engines; nothing may be skipped
npm test --prefix ui
scripts/lint.sh
scripts/container-smoke-test.sh
```

Every acceptance scenario has a test named after its story and number. These must be among them, because a mistake would be hard to notice:

| Test | Requirement |
|---|---|
| A list of at least 50 pairs of spellings, each finds the other: case, accents, marks, "C#", "ß", numbers, writing without spaces | FR-003 to FR-005, SC-003 |
| "b b c" does not find a gist that only has a "b" and a word with "c" | FR-002, FR-004 |
| A list of at least 50 mistyped words finds the right gist as similar; no search has the same item in both lists | FR-006, FR-007, SC-004 |
| Every combination of verdicts, up to two tags and a word, over several pages, compared with a simple second way to decide | FR-009 to FR-012, SC-005 |
| The same library in SQLite and PostgreSQL gives the same answers, to the letter | FR-023 |
| Each way to change a gist's text or tags is found by the next search: finished, reprocessed, "what watching adds" written later, deleted | FR-008, FR-019, [R2](./research.md#r2-how-the-index-stays-right) |
| Two searches at once while the index is built: both are right, and it is built once | R2 |
| A library made by v0.8.0 is found by a word of each title and each TL;DR, without reprocessing and without a call to a model | FR-008, SC-007 |
| 2,000 gists: 19 of 20 searches answer in time | SC-002 |
| A word, a tag and a mistake in a request are nowhere in the log, also when it fails | FR-022 |
| The answers of a server that answers in the wrong order: the list has those for what stands in the field | Edge cases |
| Typing does not add a step for "Back" | FR-017 |
| A gist opened with the middle button: the new tab has no search. After signing out and in again, neither has the old one | FR-017, FR-022 |
| A rated gist that does not fit any more: row, place and number stay; after loading again it is gone | FR-019 |
| A finished video comes in at its place, not at the top; one that is hidden is still announced | FR-019, edge cases |
| Adding at the link field and by sharing clears; the browser button in another tab and a link that is known already do not | FR-020 |
| A video plays on through every change of the search | FR-018 |
| The marked word is visible in the row at 320 px, also when it is far back in a long text | FR-021 |
| Phone: after each letter the search is directly under the bar, also with one result and with none | [contracts/ui.md](./contracts/ui.md#on-a-phone) |
| The list begins at most 50 px lower than without the search. With the filters open, at least one whole gist at 360 × 640 | SC-008 |
| Ten results opened one after the other in each of the four layouts: same search, same place | SC-006 |
| No sideways scrolling, from 320 px to 21:9, in every state. No control under 44 × 44 px, or under 32 px in the search where there is only a mouse | FR-024 |
| Accessibility check of every state, light and dark; order of the focus; where it goes after ×, "Clear" and Escape | FR-025, SC-009 |

## 3. By hand, once before the release

With a real library, on the owner's devices:

| # | Do | Expect |
|---|---|---|
| 1 | After the update, search for a word of an old gist | It is there, and nothing had to be reprocessed |
| 2 | Type on the phone with its keyboard open | The first result is visible above the keyboard, and typing does not stutter |
| 3 | Type a name as you would say it, without accents and full stops | The gist is found |
| 4 | Mistype it on purpose | "Nothing fits exactly", and the gist below |
| 5 | Look for one gist that you remember only roughly | It is open within 15 seconds (SC-001) |
| 6 | Choose "Watch" and a tag, read two of the gists, go back each time | Same list, same place |
| 7 | Share a video to Winnow while a search is set | The search is gone, and the video is at the top |
| 8 | Look at the similar ones of ten searches of your own | They are helpful more often than not. If not, US5 can be made stricter or left out |
| 9 | `docker service logs` after all this | None of the words that you typed |

# Validation: The Owner's Taste

What was run against a real model or by hand, and what came out. Automated tests are not listed here.

## T040: samples with the default description (2026-12-22)

Real pipeline, `gpt-6.1-sol`, full recordings, seven samples with an expected verdict, five runs each:

```bash
dotnet run --project evals/Winnow.Evals -- --captions evals/recordings --repeat 5 --only <the seven samples>
```

| Criterion | Needed | Result |
|---|---|---|
| SC-003 verdicts as expected | at least 28 of 35 | **31 of 35** |
| SC-008 entertainment marked as a close call | at most 1 of 5 | 0 of 10 |
| SC-010 parts start at a valid place | all | all, in 35 of 35 gists |
| SC-011 tokens against v0.1.0, without ratings (reported) | — | 1.37 times |

| Sample | As expected | Close calls |
|---|---|---|
| 70-minute lecture | 5 of 5 | 0 |
| 20-minute explainer | 4 of 5 | 0 |
| Productivity tips | 5 of 5 | 0 |
| Expert tasting show | 2 of 5 | 0 |
| Workout video | 5 of 5 | 1 |
| Staged challenge | 5 of 5 | 0 |
| Comedy sketch | 5 of 5 | 0 |

**Read** (by the coding agent, not yet by a person): one whole gist of each sample, and the reason of every verdict.

- No substance part that only repeats a key point.
- No reason that claims something neither the gist nor the list says. Reasons with words that their gist does not contain were compared with it one
  by one.
- Trivial remarks are sometimes marked as substance, for example a request for water in the staged challenge. It did not change a verdict.
- The misses are all a Skip of the tasting show or the explainer, as in the planning tests.

## T077: invented owners (2026-12-22)

```bash
dotnet run --project evals/Winnow.Evals -- --taste yes --repeat 3
```

The same model, the default description, three invented owners, ten videos they have not rated, three runs each:

| Owner | No ratings | 10 ratings | 30 ratings |
|---|---|---|---|
| Wants things made and repaired | 6, 6, 6 | 9, 9, 9 | 10, 10, 10 |
| Wants ideas and reasoning | 5, 5, 5 | 8, 8, 8 | 10, 10, 10 |
| Watches to relax | 1, 1, 1 | 10, 10, 10 | 10, 10, 10 |

- **SC-004 is met** for all three (needed: two): at least 8 of 10 with ten ratings, and more than without.
- **SC-011, reported only**: 30 ratings add 1,544 weighted tokens to a verdict. With the 1.37 of T040 that makes about **1.51 times** the tokens of
  v0.1.0, a little over the target of 1.5.
- **SC-003 was not run again**: without ratings, the verdict step gets the same input as in T040.
- Reasons in the owner's own words were not part of this test.

## T104: quickstart section 3 with a real model (2026-12-22)

A database made by the published image of v0.1.0 with four of the public samples, then opened with this version. `gpt-6.1-sol`, invented ratings.
All 33 model calls together: 76,043 tokens read and 11,979 written.

| Step | Result |
|---|---|
| Upgrade | All four old verdicts, reasons and marks are there; no gist claims a list |
| 1 | A 15-minute tips video: Skip after 35 s. A 35-minute talk: Skim with one marked part after 45 s (**SC-006 met**: under 3 minutes) |
| 2 | Rated, with reasons, words and the watched mark. Taps and the unchanged page are tested in a browser (SC-001) |
| 3 | With the opposite description the talk became a Skip after 2.5 s (**SC-007 met**: under 30 s). Everything else in the gist was the same |
| 4 | Two gists of v0.1.0 had their list and a new suggestion after 15.5 s and 14.9 s, with the gist unchanged |
| 5 | Shows both ratings that were considered, and after the reset that the description has changed |
| 6, 7 | The kept rating moved to the new gist with its reason. With "forget", nothing was left |
| 8 | The first export had the description and all 5 ratings, with captions for the deleted gist only. After both resets: the default and no ratings |
| 9 | The plan said 11 calls, one of them for a missing list, and that is what it took. A video submitted meanwhile was done after 45 s. The next plan had no list to write |
| 10 | Restarted during a check: "interrupted after 1 of 5", with its tokens; the last result was still there |
| 11 | With a wrong model for `verdict`, the gist was complete, with "Winnow could not make a suggestion" and "Try again" |

The log had no error, and neither the descriptions, the words of a rating, nor the key.

Not tried by hand: a real phone. The browser tests run at 360 px with touch.

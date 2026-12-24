# Quickstart & Validation: The Owner's Taste

How to check that feature 003 works. Set-up, local run and authentication are as in the
[quickstart of spec 001](../001-youtube-gist/quickstart.md). Shapes are in [contracts/](./contracts/) and [data-model.md](./data-model.md).

## 1. Automated tests (no network, no live model)

```bash
scripts/run-tests.sh
scripts/coverage.sh
```

Every acceptance scenario has a test named after its story and number, for example `US1_S9_A_resubmitted_video_shows_the_kept_rating`. They are
in `tests/Winnow.Web.Tests/Stories/Taste/`, because spec 001 uses the same numbers. The persistence tests also run against PostgreSQL (`WINNOW_TEST_POSTGRES`, see spec 001).

These must be among them, because a mistake would be hard to notice:

| Test | Requirement |
|---|---|
| The gist step's input contains neither the description nor a rating, whatever they are | FR-013 |
| The verdict step's input contains no caption text, and never the item's own rating | FR-013, FR-020 |
| A redo leaves every stored field of the gist unchanged | SC-002 |
| A rating given during a redo points at the suggestion that was shown | Edge case |
| Removed items appear nowhere outside the taste page, the export, the selection and the check | FR-008 |
| After both resets the database has no owner's text, rating or removed item | SC-009 |
| Logs at every level have no description, reason, title or maker | FR-028 |
| A rating line is never over 190 characters | SC-011 |
| Migration from v0.1.0 keeps every verdict, reason and mark, on both databases | Migration |

## 2. Evaluations (a real model, on demand)

```bash
dotnet run --project evals/Winnow.Evals -- --captions evals/recordings --repeat 5     # samples
dotnet run --project evals/Winnow.Evals -- --taste --repeat 3                         # invented owners
```

`--repeat` and `--taste` are part of this feature. Run no more than about five calls at once: the provider may answer with HTTP 429.

| Expect | Criterion | Planning tests |
|---|---|---|
| At least 28 of 35 verdicts as expected | SC-003 | 31 |
| For each of two invented owners, at least 8 of 10 with ten ratings, and more than without | SC-004 | 8 to 10; without: 6, 5 and 1 |
| Entertainment samples marked as a close call in at most 1 of 5 runs | SC-008 | 0 |
| All times valid; a person finds no substance part that only repeats a key point | SC-010 | times valid; reading still to do |
| At most 1.5 times the weighted tokens of today, with 30 ratings. Reported only, for now | SC-011 | 1.5 |

Weighted tokens of today's gist, for the comparison (average of five runs): lecture 26,644; explainer 11,073; productivity 11,040; wine show
10,865; workout 8,572; challenge 5,030; sketch 4,719. They hold for `gpt-6.1-sol` only.

## 3. Manual checks (phone, or 360×740)

| # | Do | Expect | Spec |
|---|---|---|---|
| 1 | Submit a padded tips video and a lecture | Both gists list what watching adds; the first has mostly filler. A time opens the video there | US2 |
| 2 | Agree on one, correct the other and tap a reason. Then open one video from its gist | One tap, two taps, and one more for the reason. "I watched it" is on for the opened one. The page stays where it is. The library shows "You: …" | US1, SC-001 |
| 3 | Write the opposite into the taste description, then "Suggest again" | The old suggestion stays until the new one arrives by itself. The rest of the gist is the same | US3 |
| 4 | "Suggest again" on a gist from v0.1.0 | It takes about as long as a new gist, and then has the list as well | FR-017 |
| 5 | Open "What this suggestion was based on" | The ratings considered, and whether the description has changed | FR-021 |
| 6 | Delete a rated gist, and submit the video again | The delete page says what is kept. The new gist shows the rating once it is done | US1-S8, S9 |
| 7 | Delete another one with "Forget my rating as well" | It is gone from the taste page and the export | FR-008 |
| 8 | Export, reset the description, remove all ratings, export again | The first file has everything; the second has the default and no ratings | US4, SC-009 |
| 9 | With 10 or more ratings, start a check and submit a video meanwhile | The video is not held up. The result shows both counts, the differences and, in the details, the tokens | US5 |
| 10 | Restart Winnow during a check | It is shown as interrupted, and lists that were already written are still there | Edge case |
| 11 | Set the `verdict` task to a wrong model and submit a video | The gist is complete, with "Winnow could not make a suggestion" and "Try again" | US3-S5 |

## 4. Upgrade from v0.1.0

1. Back up the database: the migration cannot be undone.
2. If `Llm:Tasks:gist:MaxOutputTokens` is set, raise it to at least 4,000.
3. Start the new version. Older gists show their verdict as before, without a list of what watching adds.

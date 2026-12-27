# Quickstart & Validation: Tags on Gists

How to check that feature 005 works. Set-up is as in the quickstarts of [spec 001](../001-youtube-gist/quickstart.md) and
[spec 004](../004-interface-rearchitecture/quickstart.md). Shapes and states are in [contracts/](./contracts/) and [data-model.md](./data-model.md).

## 1. What you need in addition

Nothing. The task `tags` uses the model of `gist` unless `Llm__Tasks__tags__Provider` and `Llm__Tasks__tags__Model` name another one.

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
| The requests to `gist` and `verdict` are the same, byte for byte, with and without tags in the library | FR-009, SC-007 |
| The request to `tags` has no "Best for", verdict, rating, taste description, channel or captions | FR-004, FR-025 |
| No tag is in the log, also when the step fails or drops one | FR-025 |
| Spaces, hyphens and dashes: one tag, in the library's spelling. Always lower case | FR-003, FR-006 |
| A tag that cannot be used, such as one with a key that is too long, does not cost the others | FR-008 |
| A provider that does not answer: finished without tags after 30 seconds | FR-008 |
| A gist read while it is replaced: the old one or the new one, never parts of both | FR-022 |
| No answer, an empty one, and one with only unusable tags: the gist is finished, with its verdict | FR-008 |
| A rated gist is deleted: no tag row is left | FR-010 |
| At most two rows at the five widths, with "Close call" and five tags of 30 characters, in each engine | SC-002 |
| "Saving…" and "Saved" move no tag and do not change the height of the line | FR-016 |
| Title of three lines at 360 × 640: verdict and tags visible without scrolling | SC-001 |
| Reprocessing stopped by a restart, and failed, at each step: every value of the old gist is the same | SC-006 |
| Rating, answered suggestion, watched mark and place in the list after reprocessing | FR-021, SC-006 |
| Reprocessing makes no request to YouTube | FR-020 |
| Reprocessing with "Suggest again", with a second press, with a rating and with deleting in between, in each order | Edge cases |
| No verdict: reprocessing has failed. No tags: the new gist has the old tags | FR-022 |
| Upgrade of a v0.4.0 database with data, SQLite and PostgreSQL: nothing is lost, nothing is sent to a model | FR-022b |
| Accessibility check of the line and of every state of "Reprocess", light and dark | FR-018 |

## 3. Quality of the tags (a real model, only by hand)

```bash
dotnet run --project evals/Winnow.Evals -- --secrets "$PWD/secrets" --tags yes --repeat 10                  # invented pairs
dotnet run --project evals/Winnow.Evals -- --secrets "$PWD/secrets" --captions evals/recordings --repeat 5  # samples, now with tags
```

The model is set as for the app, with `Llm__Providers__…` and `Llm__Tasks__gist__…` as environment variables or as files in the secrets folder.
The path of that folder has to be absolute. The recordings are not in the repository ([how to make them](../../tests/Fixtures/README.md)).

| Look at | Expect |
|---|---|
| Gists with 3 to 5 tags that follow the rules | At least 95% (SC-003) |
| Pairs on the same subject that share a tag | At least 9 of 10 runs (SC-004) |
| Pairs on unrelated subjects that share one | At most 1 of 10 runs (SC-004) |
| The same pairs in a library of 1,000 invented tags, some used often | As above ([research R3](./research.md#r3-reusing-the-librarys-tags)) |
| Gists whose maker has the name of a program or project | It is a tag in at least 9 of 10 runs when the gist is about it, and never otherwise (FR-004) |
| The printed tags beside each TL;DR, read by a person | None for something that the gist does not say, apart from the wider field (SC-005) |

## 4. By hand, once before the release

| # | Do | Expect |
|---|---|---|
| 1 | Submit a video | Verdict and tags directly under title and channel; "Best for" only in the open line |
| 2 | Submit a second one on the same subject | It has at least one tag of the first, written the same way |
| 3 | Open a gist from before the update | The verdict alone, no gap |
| 4 | Rate it, press "Reprocess", go on reading | The old text stays; then the new one with tags appears, and rating and place are the same |
| 5 | Set a wrong model name, restart, press "Reprocess" | The old gist stays, with a reason and "Try again" |
| 6 | Turn a phone on its side and back with a gist open | The number of tags follows the layout, never more than two rows |

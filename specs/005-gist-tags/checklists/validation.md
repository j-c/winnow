# Validation: Tags on Gists

What was gone through by hand or measured before the release, and what came out. Automated tests are not listed one by one.

## T001: before the first change (2026-12-26)

The unchanged code of `main` after v0.4.0, on the same machine as everything below, two processes at a time.

| Tests | Passed | Failed |
|---|---|---|
| Core | 505 | 0 |
| Infrastructure, with SQLite and PostgreSQL | 331, one skipped as always | 0 |
| Web | 440 | 0 |
| Interface (Vitest) | 126 | 0 |
| Browser tests in Chromium, Firefox and WebKit | 266 in each, 798 in all | 0 |

Line coverage of `src/` was 100%, and all checks of `scripts/lint.sh` passed.

## T043: quality of the tags (2026-12-27)

Model `gpt-6.1-sol`, prompt as in [prompts.md](../contracts/prompts.md), which did not have to be changed. Ten pairs on one subject and ten unrelated
ones, all invented and written before the first run. Each ran ten times alone and ten times in a library of 1,000 other tags.

| What | Needed | Found |
|---|---|---|
| Gists with 3 to 5 tags that follow the rules (SC-003) | 95% | 800 of 800 |
| Pairs on one subject that share a tag (SC-004) | 9 of 10 | alone 100 of 100, in the large library 100 of 100 |
| Unrelated pairs that share one (SC-004) | at most 1 of 10 | 0 of 200 |

**Read beside the gists (SC-005)**: every different tag that a gist got, 3,105 tags in all, by Claude and not yet by the owner. Seven say more than
their gist does: "capital gains tax" and "capital gains taxes" (twice each) where it only says "taxes", and "varroa mites", "active management" and
"investment psychology" (once each) for something that it describes and does not name. All others are named in the gist or are its wider field. So
SC-005 is met in 99.8% of the tags and not in all. The prompt stays as it is: a stricter one would cost good tags for the sake of these.

**The samples** are public videos in full length, five runs each. 13 of the 14 have captions that make a gist. The provider refused some calls of the
first run (HTTP 429), so three samples were run again with fewer calls at once.

| What | Needed | Found |
|---|---|---|
| Gists with 3 to 5 tags that follow the rules, after the rules have dropped what cannot be used (SC-003) | 95% | 65 of 65 |
| Gists for which nothing had to be dropped | not a criterion | 55 of 65 |
| Verdicts as expected (003 SC-003) | 28 of 35 | 30 of 35 |
| Entertainment marked as a close call (003 SC-008) | at most 1 of 5 | 0 of 10 |

All ten dropped tags came from two samples. Run again five times each, now with the dropped tags named, it was always the name of the channel, which
FR-004 then ruled out. In both samples it was also the subject: a talk about the program Blender on the channel of that name, and an explanation of
Wikipedia on Wikipedia's.

## T074: the name of the channel as a tag (2026-12-27)

Decided by the owner: it is a tag only when the video is about it. So code no longer drops it, and the evaluation tries whether the model can tell.
Nine invented gists, each ten times without a library and ten times with that name as one of its tags. Of those on another subject, some have the
name in the title and some in the text.

| What | Needed | Found |
|---|---|---|
| The name is a tag when the gist is about it, or it is the wider field (4 gists) | 9 of 10 | 80 of 80 |
| It is a tag when the gist is about something else (5 gists) | never | 0 of 100 |
| The two samples from above, five runs each: gists for which nothing had to be dropped | not a criterion | 10 of 10 |

The prompt is the same as in T043, so its figures still hold. The ten pairs of each kind ran once more in both libraries, with the same result.

After this change all code tests ran again: Core 640, Infrastructure 390 and one skipped, Web 479, interface 134, none failed, and every line of
`src/` is covered. In the browsers the tests of this feature ran again in all three engines; the interface itself did not change.

On GitHub two of the browser tests then failed in every engine. The page was right: the font of the system is wider there, and the tests expected
one row on a phone and a title of exactly three lines. They now check what the spec promises, and pass with both fonts.

## T070: from v0.4.0 to the new image (2026-12-27)

The published image of v0.4.0 was filled with an invented library: a full, a partial and a failed gist, a rated and a deleted one, a description of
the taste and a check. Then the new image ran on the same volume.

| What | Found |
|---|---|
| Values that the API told before and tells after | 4,703 the same, none missing. Different are only request IDs and the time of the export |
| Rows in the database | The same in every table, plus an empty table for tags |
| Calls to the model by the update | None. The old gists have no tags |
| Reprocessing one of them | New text, four tags and a new suggestion after 1.6 s. Rating, transcript and place in the list as before |
| The same with a model that answers nonsense | Failed after three tries. The gist from before stayed whole, with the reason |
| Tags with unusual letters | Folded in the image as in the tests: full width letters, a ligature, capitals with accents |

## T071: with a real model and public videos (2026-12-27)

Quickstart §4, model `gpt-6.1-sol`, captions fetched from YouTube. Asked through the API; how the page shows these states is tested in all three
engines.

| Row | Found |
|---|---|
| 1. Submit a video | Five tags and a verdict after 34 s, for a video of 3 minutes |
| 2. A second one on the same subject | It took "vegetable gardening" from the first, written the same way |
| 3. A gist from before the update | No tags in the API (T070). The line without a gap is a browser test |
| 4. Rate and reprocess | Two gists: the old one stayed whole until the new one was there. Rating and place in the list as before |
| 5. A wrong model name | Failed after 93 s and three tries. The old gist stayed, with a reason. The reason says that trying again often helps, as it does for a new video |
| 6. Turn a real phone | **Open**: for the owner |

**Time for a video of 60 minutes and 46 seconds (SC-007, at most 3 minutes)**: 46 s from submitting and 32 s from "Reprocess". Of the five tags, one
had another word afterwards ("uncertainty management" instead of "ambiguity management"), because a gist does not see its own old tags.

The log named the number of tags and never a tag.

## T069: final complete run (2026-12-27)

`scripts/lint.sh`, `scripts/run-tests.sh code`, all browser tests, `scripts/container-smoke-test.sh` and `scripts/secret-scan.sh`, on the finished code.

| Part | Result |
|---|---|
| Core, Infrastructure and Web | 643, 390 and 478 passed, one skipped as always; line coverage 100%, branches 96.7% |
| Interface (Vitest) | 134 passed |
| Browser tests in Chromium, Firefox and WebKit | 318 in each, 954 in all, passed |
| Image | 18 of 18 checks passed |
| Secrets | None found, in the commits and in the files not committed yet |

The complete browser run before it passed 953 of 954. What it and the tries before it showed:

| Seen | Cause | Done |
|---|---|---|
| Chromium: a video whose captions could not be fetched was not tried a third time (once) | Winnow: what became due between the look for work and the question how long to sleep was missed until the next signal. The gap was there before this feature | Corrected (T073), with a test for each of the three kinds of waiting that failed before |
| All engines at 360 px: the page was 6 px too wide with a long tag in the open part | Winnow: a column of the new line could not shrink | Corrected in `Suggestion.vue`, found by the test for SC-002 |
| The verdict stood 3 px higher than the tags | Winnow: styles | Corrected, with a test in every engine |
| Chromium on a phone: the accessibility check found a link that was too small | The test: it looked while the link was half under the bar, which stays in its place | It looks from the top of the page |

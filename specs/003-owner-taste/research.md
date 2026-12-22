# Research: The Owner's Taste

**Feature**: [spec.md](./spec.md) | **Plan**: [plan.md](./plan.md)

R1 to R5 rest on test runs of 2026-12-21 and 2026-12-22, all on one model (`gpt-6.1-sol`). Token use is written as input + output, or as
**weighted tokens**: input plus five times output, as in SC-011. The prompt texts that were tested are in
[contracts/prompts.md](./contracts/prompts.md).

## R1. Where the verdict is made

**Decision**: Two steps. The gist step reads the captions and also writes what watching adds (called **additions** in code and API). A small
verdict step then reads the finished gist, the taste description and the ratings.

**Rationale**: Seven public evaluation samples with an expected verdict, five runs each:

| Way of working | As expected |
|---|---|
| One call writes gist and verdict (today) | 28 of 35 |
| Second call that reads the captions again | 30 of 35 |
| Verdict from the gist alone, without additions | 20 of 35 |
| **Gist with additions, then a small verdict step**, with today's rules as the taste description | 21 to 22 of 35 |
| The same, with the default description and the time shares of R2 | 28 of 35 on the gists used for tuning, **31 of 35 on newly made ones** |

**Alternatives considered**:
- *Taste inside the gist prompt*: one call fewer, but the taste could then change the gist (Principle IV), and a new verdict or a check would
  need whole new gists.
- *A second call that reads the captions*: not better, and it doubles the input.

## R2. Default taste description and time shares

**Decision**: Ship the text D4 in [contracts/prompts.md](./contracts/prompts.md) as the default description. Give the verdict step one computed
line that says roughly how much of the time is carried by the key points, is substance beyond the gist, and is filler.

**Rationale**: Today's rules said Skim as soon as any addition was substance. D4 says that small extras in a padded video are not worth the
minutes. The text alone still sent the lecture to Skim, because a list of parts does not show how much of the time they fill. The start times
do: each part lasts until the next one starts. On the samples, filler was at most 21% of the lecture and the explainer, and at least 29% of the
padded tips videos. The shares are arithmetic on data the gist already has, need no model call, and work for any source with ordered places.

D4 was tuned on the samples and then tried on 20 invented videos (36 of 40 as expected) and on newly made gists. Tuning stopped there, so
that it does not fit seven videos and nothing else.

**Known misses**: two of five runs each for the explainer and the expert tasting show are Skip instead of Watch or Skim.

## R3. Do ratings teach anything, and how many are needed?

**Decision**: Put ratings into the verdict prompt as short examples, newest first. No training, no embeddings.

**Rationale**: Three invented owners with fixed rules, ten videos they had not rated, two or three runs for each number of ratings:

| Owner | No ratings | 3 | 5 | 10 | 30 |
|---|---|---|---|---|---|
| Wants things made and repaired | 6 | 6 | 7 | 8 to 10 | 10 |
| Wants ideas and reasoning | 5 | 6 | 6 to 7 | 8 to 9 | 10 |
| Watches to relax | 1 | 8 to 9 | 9 | 10 | 10 |

The labels were fixed before the first run. The data is in `evals/Winnow.Evals/taste-samples.json`.

**Limits**: the videos are clear cases and the owners never contradict themselves. Reasons in the owner's own words were not tested.

**Alternatives considered**: a classifier trained on the ratings (needs far more of them, and explains nothing); embeddings to find similar
items (another model task and stored vectors, for a list of at most 30 lines).

## R4. How a rating is written into the prompt

**Decision**: One line for each rating, at most 190 characters: verdict, reasons, "watched", what had been suggested, maker, minutes, share of
filler, and the start of the TL;DR. The TL;DR excerpt gets what is left of the 190 characters, usually at least 60. The owner's own words
are cut to 100 characters here, or less when there are many reasons, and the maker to 30; the full text is stored.

**Rationale**: Lines of about 190 characters, 45 to 50 tokens, taught as well as lines three times as long. Thirty of them came to 5,700
characters and about 1,400 tokens. A fixed line length keeps SC-011 true whatever the owner writes.

## R5. Token use (SC-011)

**Decision**: Keep 30 ratings as the default limit, with the line length of R4 and additions of under 100 characters.

| Weighted tokens against today's gist | Factor |
|---|---|
| Gist with additions and a verdict, no ratings | 1.36 |
| The same with 30 ratings | 1.50 |

The verdict and its rules leave the gist prompt, which pays for part of it. There is no slack: a short video costs relatively more (up to about
2.1 times), a long one less (1.2 times). The evaluation program reports the factor, so that a change of prompt that breaks it is seen.

`Llm:Tasks:gist:MaxOutputTokens` has to rise: gists with additions used up to 1,810 output tokens, and the default is 2,000. The new default
is 4,000. A deployment that sets a lower value itself has to raise it; the release notes say so.

## R6. Long sources

**Decision**: Each section summary also lists its own additions (at most 8). They go into the notes that the final gist call reads, and that
call writes the final list of at most 12.

**Rationale**: Tried by forcing a 70-minute lecture through sections. All three gists had 12 additions spread over the whole length, 5% filler,
and the verdict Watch, the same as from a single call.

## R7. Additions for gists made before this feature

**Decision**: A model task of its own, `additions`, reads the stored gist and captions and returns only the list. It runs when a verdict is
redone or a check needs it, and is stored with the gist. A source too long for one call is read in sections, each with an equal share of the 12
places.

**Rationale**: The second call of the first prototype worked this way, and its lists were accurate. The gist itself is only read, so it cannot
change (FR-017).

**Alternatives considered**: making the whole gist again (it would change, and the spec forbids that).

## R8. Storing suggestions, and what a rating answers

**Decision**: Suggestions get their own table and are never changed. A redo adds a row, and the newest one is current. A rating points at the
suggestion that was on the screen.

**Rationale**: It covers three requirements at once: the gist stays byte for byte the same on a redo (SC-002), a rating given during a redo
records the suggestion that was shown, and everything a verdict was made with stays available for calibration (FR-008, FR-021). The rows are
small. A suggestion that moves with a kept rating is marked as belonging to an earlier gist. Otherwise it would be shown as the verdict on the
new gist when the new verdict failed.

**Alternatives considered**: verdict columns on the gist plus a copy in the rating (two shapes of the same data, and the race during a redo
stays open).

## R9. Keeping a rating when its gist is deleted

**Decision**: Deleting a rated item marks it as removed and clears what is not needed for calibration. The row, with its gist, captions,
suggestions and rating, stays. A query filter hides removed items everywhere except on the taste page and in the learning code. Forgetting the
rating deletes the row and everything with it.

When the video is submitted again, a new item is made. Once its gist is done, the rating moves to it and the removed item is deleted. If the
new attempt fails, the kept rating has lost nothing.

**Rationale**: FR-008 keeps nearly everything an item has. A second set of tables for the same data would need its own code for reading,
exporting and checking.

**Alternatives considered**: a JSON snapshot in the rating (a second format that has to follow every change of the gist); moving the rating as
soon as the video is submitted (a failed attempt would lose the kept gist text).

**Consequence**: the unique index on the video covers only items that are not removed. SQLite and PostgreSQL both support that.

## R10. Redoing a verdict in the background

**Decision**: A finished item carries a suggestion state: `Ready`, `Pending` or `Failed`. The existing workers claim pending ones with the
item's lease, before queued items. For a new item the verdict is made inside its normal processing, and the item is done afterwards.

**Rationale**: A verdict took about 3 seconds, but one that needs additions first takes as long as a gist, which must not block a request. The
item table is already a durable queue with leases and restart handling. A new verdict that somebody waits for goes first because it is short.

If an item is interrupted after its gist was stored, processing goes on with the verdict and does not make a new gist.

**Alternatives considered**: doing it inside the request (blocks, and is lost on a restart); a second queue (Principle II).

## R11. The check

**Decision**: One background runner beside the item workers, one model call at a time. Results are stored one row for each rating. A check that
was running when the app stopped is marked as interrupted.

**Rationale**: It cannot take a worker away from new submissions. One call at a time also keeps clear of the provider's rate limit: eight
parallel test runs were refused with HTTP 429. With 30 ratings a check is 60 short calls, a few minutes.

Rows, unlike a stored total, disappear with their rating, so that resetting the ratings leaves nothing behind (SC-009).

## R12. The taste description and its versions

**Decision**: The owner's text is stored in one row; no row means the default. Each suggestion records a SHA-256 hash of the text it used. Texts
that were used are kept by hash. A reset deletes the owner's texts and leaves the hashes.

**Rationale**: The hash answers "has it changed since?" (FR-021) for both kinds of text. Deleting the texts keeps the promise of SC-009. The row
also holds the hash of the default it was edited from, so Winnow can say when the default has changed (FR-025).

## R13. Contracts of spec 001

**Decision**: `specs/001-youtube-gist/contracts/openapi.yaml` and `gist-output.schema.json` stay the single, living contracts and are updated
in place during implementation. This folder describes the changes and holds only new files.

**Rationale**: Tests and the build already read those files. A second copy would drift.

## R14. Verdicts for other kinds of content

**Decision**: The stored values stay `Watch`, `Skim` and `Skip`. `Watch` means taking in the whole source. Only its label depends on the kind of
content ("Read" for a paper or an article), and that label comes with the spec that adds the kind.

**Rationale**: The [design research](../../docs/design/interface-redesign/README.md) asks for a verdict that does not depend on the type, so that a
rating works the same for every kind of content. The three values already do that. Renaming one would change the API and the stored data and
gain nothing.

## R15. Noticing that a video was opened

**Decision**: Every link to the video on Winnow's pages reports the click with a small script (`fetch` with `keepalive`), and the browser follows
the link as usual. The mark is stored on the item, because a video is often opened before it is rated.

**Rationale**: The link stays a plain link to YouTube, so a phone still opens it in the YouTube app. `keepalive` lets the report finish when the
page goes to the background.

**Without JavaScript** the click is not noticed, and the owner can set the mark by hand.

**Alternatives considered**: a link to Winnow that records and redirects (phones may then open the browser instead of the app, and a copied
link points at Winnow); the `ping` attribute of links (switched off in some browsers, and it cannot send the antiforgery token).

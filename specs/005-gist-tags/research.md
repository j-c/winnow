# Research: Tags on Gists

**Feature**: [spec.md](./spec.md) | **Plan**: [plan.md](./plan.md)

R2, R3 and R7 rest on trials of 2026-12-26. The model was `gpt-6.1-sol`, and all gists were invented ones (`evals/Winnow.Evals/taste-samples.json`).

## R1. Where tags are made

**Decision**: A small model call of its own, the task `tags`, after the gist and the verdict. It reads the finished gist, the title and tags of the
library. It falls back to the settings of `gist`.

**Rationale**: To reuse tags, the model has to see the tags of other gists. Those show what the owner is interested in, and the step that writes the
gist must not know that (constitution IV, 003 FR-013). A step of its own can also fail without harming the gist (FR-008). In the trials a call took
3.5 seconds (median), with about 80 tokens out, and in between 700 and 1,700, depending on how many
tags the library has.

**Alternatives considered**:
- *A field in the gist step*: no extra call, but it needs the library's tags in the gist prompt, or cannot reuse any.
- *Together with the verdict*: the verdict must not change (FR-009), and "Suggest again" would touch the tags.

## R2. What the prompt asks for

**Decision**: 3 to 5 tags **from the particular to the general**: first what the video is about, last the wider field, such as "baking" or
"cycling". The text is in [contracts/prompts.md](./contracts/prompts.md).

**Rationale**: The first text only asked for subjects. In a young library its tags were too special to group anything: two videos about repairing a
bicycle had none in common. 21 gists were tagged one after the other, in two orders, starting without any tags:

| | Subjects only | With the wider field | Final text, with titles |
|---|---|---|---|
| Pairs on related subjects that share a tag, of 11 named before the run | 5 and 5 | 9 and 9 | **10 and 8** |
| Different tags for 21 gists | 84 and 78 | 69 and 66 | 63 and 65 |
| Other pairs that share a tag, of 199 | 6 and 2 | 8 and 4 | 11 and 6 |
| Tags that break FR-003 | none | none | none |

The other pairs share a subject too, though a smaller one: "furniture restoration" for a chair and a cupboard, "habit formation" for sleep and a
journal. The weakest were "meal planning" for a kitchen mixer and "habit formation" for a grocery budget.

The wider field is often not a word of the gist, so FR-001 and FR-004 now say that it is allowed.

The last column is the text of the contract, word for word, with invented titles. All of its 42 answers had 3 to 5 tags.

**Decided afterwards by the owner**: tags are always in English and lower case. In the trials the gists were English, and names could have capitals.
Code puts every tag in lower case, so names and abbreviations no longer differ by capitals.

**Not tried**: other models, English tags for a gist in another language, and libraries that grew over hundreds of real gists. The evaluation (R9) can
cover the first.

## R3. Reusing the library's tags

**Decision**: Give the model at most 300 tags of the library and tell it to use one that means the same. First come tags of which a word occurs in the
gist or title, then the most used ones. Afterwards code compares tags without regard to spaces and hyphens, and takes the spelling that the library
has. For a gist in another language than English hardly any words match, so it gets the most used tags.

**Rationale**: The model wrote a second gist on the subject of an invented one. In every try, it got at least one tag of the first:

| Other tags in the library | First prompt | Prompt with the wider field |
|---|---|---|
| none | 24 of 24 | 8 of 8 |
| 300 | 24 of 24 | 8 of 8 |
| 1,065 | 24 of 24 | not tried |

These pairs are closer to each other than two real videos would be, so the numbers show that reuse works, not how often. With 1,065 tags, a few of
the chosen ones named only a side remark of the gist ("bathroom organization" for one sentence about an organizer). So the list has
a limit, which also keeps the call small in a large library.

The choice of the 300 out of 1,065 was tried with the final text: 12 of 12 pairs shared a tag. But only 31 of the 42 tags of the first gist were in
the list for the second one, because a word such as "woodworking" often does not occur in the text. In that trial all tags were used equally often.
In a real library the wide tags are the most used ones and get in that way, which the evaluation has to show with a library that has counts. Up to 300
different tags, which is about 100 gists by these trials, all of them are sent and the question does not come up.

**Alternatives considered**: embeddings to find similar tags (another model task and stored vectors, for something that already works); a second call
that merges tags (more calls, and it would change tags that the owner has seen).

## R4. How tags are stored

**Decision**: One table, `GistTags`: gist, place, name and key. The key is the name without spaces and hyphens, and has an index. There is
no table of tags.

**Rationale**: A tag exists as long as a row has it, so one that no gist has is forgotten by itself (FR-007). Finding or counting gists with a tag is
one query on the index (FR-024). Renaming or joining tags later is one update.

**Alternatives considered**: a table of tags with a join table (needs clean-up of unused tags; can come when a tag gets properties of its own); JSON in
the gist (cannot be searched the same way on SQLite and PostgreSQL).

## R5. Two gists at the same time

**Decision**: Nothing special. Gists that are made at the same time do not see each other's tags, and can get two words or two spellings for one
subject. The owner accepts that for now.

**Rationale**: It needs two videos on one subject within the same seconds. Two spellings have the same key and are found together. Two words stay
until one of the gists is reprocessed.

**Alternatives considered**: a lock around reading, asking and storing. Gists would wait for each other, and a reprocessed gist would have to hold it
until it is stored. It can be added later without changing any data.

## R6. Reprocessing

**Decision**: Fields of its own on the finished item, with the state `None`, `Pending` or `Failed`. The item stays `Done`. The existing workers take
it, after suggestions that somebody waits for and after new submissions that are due. The new gist, tags and suggestion are kept in memory until all
are there, and one transaction then replaces the old ones.

**Rationale**:
- Setting the item back to `Queued` would hide the old gist, show it as unfinished in the list, and fetch the captions again.
- With one transaction there is never half a gist, and a restart in between only repeats the work.
- Earlier suggestions get the existing mark `OfEarlierGist`. They are then no longer current, and a rating still knows which one it answered.
- `UpdateAsync` must not write these fields, like the watched mark today: a worker with an older copy of the item would undo a request. For the same
  reason the tries are counted in a field of their own and not in `Attempts`.

| What happens | Result |
|---|---|
| The gist cannot be made | Temporary errors: two more tries with the waiting times of a new item. Then `Failed`, and the old gist stays |
| No suggestion can be made | The same. The old suggestion points at key points of the old gist, so neither half can be kept (FR-022) |
| Only the tags cannot be made | The gist is replaced and keeps the tags it had, which are about the same video |
| "Suggest again" while it is pending | Nothing more happens, since a new suggestion comes with the gist |
| "Reprocess" while a suggestion is being made | The suggestion is finished first |
| The gist is deleted | The work is stopped, and a late result finds nothing to replace |
| Somebody reads the gist while it is replaced | It is read again when the item changed meanwhile, so nobody gets parts of both |

**Alternatives considered**: a job table (a second queue next to the items, for one more kind of work); storing a second, unfinished gist (saves
repeated calls after a restart, and needs its own clean-up).

## R7. At most two lines

**Decision**: The page measures. It shows as many tags as the layout allows (3, 3, 4, 5), and takes one away until pill, "Close call", tags and "+2"
fit two lines. One tag always stays, and is cut with "…" when it is wider than the line.

**Rationale**: How many fit depends on the words, the font and the width. CSS alone can hide what does not fit, but cannot count it. A trial in
Chromium, Firefox and WebKit at 13 widths, from 360 to 3440 px, with 42 sets of tags from the model and 3 made-up ones, up to 30 wide letters: none of
the 5,265 lines took more than two rows or was too wide. Measuring took at most 32 ms for a line.

The text of a tag is 13 px instead of 14, so that more tags fit. Of the 42 sets from the model, this many show at least three tags:

| Width | Without "Close call" | With it |
|---|---|---|
| 360 px | 37, the others two | 37, the others two |
| 390 px | 42 | 42 |
| 768 px | 36, the others two | 32, eight show two and two show one |
| 1280 px and wider | 42, and four wherever the gist has four | the same |

## R8. Where "Saved" goes

**Decision**: From the line of the verdict into the open part, beside a small heading "Your verdict" above the buttons.

**Rationale**: The line is now full of tags, and "Saved" must not move them (FR-016). Verdicts and reasons are only tapped in the open part, so the
sign is nearer to the finger there. The page of a rating already has it beside a heading.

## R9. Evaluation

**Decision**: `Winnow.Evals` gets the mode `--tags yes` with a file `tag-samples.json`: invented pairs of gists on the same and on unrelated subjects,
written before the first run. The normal mode also makes tags for each sample and checks FR-001 to FR-004 as far as code can.

**Rationale**: SC-003 and SC-004 need repeated runs against a real model, which the default tests must not make (constitution V). SC-005 needs a person
who reads the tags.

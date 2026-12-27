# Implementation Plan: Tags on Gists

**Branch**: `005-gist-tags` | **Date**: 2026-12-26 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/005-gist-tags/spec.md`

## Summary

After the gist and the verdict, a third small step asks the model for 3 to 5 subject tags, and gives it the tags that the library already has. Code
checks the answer and joins spellings. The tags are stored in a table of their own and shown to the right of the verdict, in one line directly under
the title. "Best for" moves into the open part of that line.

"Reprocess" makes a finished gist again in the background, from the stored captions, and replaces the old one in one transaction. That is how older
gists get tags.

The two uncertain parts were tried first ([research.md](./research.md)): whether tags repeat enough to group by, which changed the prompt, and whether
the line stays within two rows in all layouts and engines, which it does.

## Technical Context

**Language/Version**: C# 14 / .NET 10; TypeScript 5.9 and Vue 3.5

**Primary Dependencies**: no new ones

**Storage**: SQLite or PostgreSQL through EF Core 10. One new table and four columns, one migration for each provider
([data-model.md](./data-model.md))

**Testing**: xUnit v3, WebApplicationFactory, Vitest, and Playwright for .NET in Chromium, Firefox and WebKit. A real model only in `Winnow.Evals`

**Target Platform**: Linux container on Docker Swarm, one replica. Browsers as in spec 004

**Project Type**: Web application: JSON API and single-page app in one deployable

**Performance Goals**: gist with tags within 3 minutes of submitting or reprocessing, for videos up to 60 minutes (SC-007). The step took 3.5 s
(median) in the trials

**Constraints**: closed line of at most two rows from 360 px on; the input of the gist and verdict steps does not change; no tags in the log

**Scale/Scope**: one owner; hundreds to low thousands of gists, so up to some thousand different tags; at most 300 are sent

**LLM tasks**: `tags` (new, optional, falls back to `gist`). Reprocessing uses `gist`, `section-summary`, `verdict` and `tags`

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-checked after Phase 1 design.*

| Principle | Status | How the plan complies |
|---|---|---|
| I. Spec-Driven Development | ✅ | The spec was made more exact where planning showed gaps (see below). Plan → tasks → implement |
| II. Simplicity & YAGNI (Single User) | ✅ | No new service, dependency or setting besides the model task. No table of tags, no job table, no endpoint for tags until something needs them |
| III. Provider-Agnostic LLM Access | ✅ | The step goes through `ILlmClient` as the configurable task `tags`. Calls are recorded like all others |
| IV. Faithful Gists | ✅ | Tags come from the finished gist, and the step that writes the gist never sees the library's tags. The old gist stays until a whole new one is there |
| V. Tested Core, Faked Models | ✅ | Each acceptance scenario gets a named test ([quickstart §2](./quickstart.md)). The rules for tags are pure code. Tests use the fake model; quality is measured with `Winnow.Evals` |
| VI. Owner's Data, Owner's Secrets | ✅ | Tags are readable through the API and stored as plain text, so they stay exportable. They go only to the configured provider, which the documentation says. All examples are invented |
| Tech constraints: mobile-first | ✅ | The line was tried from 360 px up |
| Tech constraints: long work does not block | ✅ | Reprocessing runs in the background, with its state on the gist |
| Tech constraints: LLM plans state tasks, no cost estimates | ✅ | Tasks are named above; no costs |

**Post-design re-check**: passes. No exception is needed.

**What planning changed in the spec**: the last tag may be the wider field, such as "baking" (FR-001, FR-004, SC-005). One tag is always shown, cut off
if it has to be (FR-012). Reprocessing fails when no suggestion can be made, and keeps the old tags when only the new ones cannot be made (FR-022). New
submissions go first (FR-022a).

**After the analysis**, the owner decided: tags are always in English and lower case (FR-003), and gists made at the same time may get different tags
for one subject (FR-006). So there is no lock around the tag step. New are the limit of 30 seconds (FR-008) and how SC-004 is counted.

**Finished feature, 2026-12-27**: checked against the constitution again, and it passes without an exception. All 15 acceptance scenarios have a test
with their number, every line of `src/` is covered, no feature code uses a provider's SDK, there is no new dependency, and what was measured is in
[validation.md](./checklists/validation.md). What was built is what this plan says, apart from the following.

- `IItemQueue.GetNextDueAtAsync` now takes the time at which the worker began to look for work. A browser test showed that a retry was never made: it
  became due between the look for work and the question how long to sleep, and was in neither answer. The worker then slept until the next signal. The
  gap was there before this feature, which would have widened it. Waiting reprocessings and expired leases had it too, and each has a test now.
- The grid of the open part got a column that can shrink. Without it, one long tag made the page wider than a screen of 360 px.
- The evaluation names the tags that were dropped, not only how many.
- The name of the channel is no longer dropped. In code it cannot be told whether it is the subject, and in the evaluation the model could, also when
  the name was in the title, in the text and in the library.

## Design in short

**New video**: captions → gist stored → suggestion → tags → finished. The tag step comes last and cannot fail the item. After a restart between the
steps, what is missing is made.

**Tag step**: it reads the tags of the other gists, picks at most 300, asks the model for English tags, applies the rules, and stores
([prompts.md](./contracts/prompts.md), [data-model.md](./data-model.md)). It ends after 30 seconds at the latest. Nothing about it is shown when it
fails; the log says that it did, without any tag.

**Reprocess**: a request sets the state to `Pending` and wakes a worker. A worker takes, in this order, a pending suggestion, a due submission, a
pending reprocessing. It makes gist, verdict and tags in memory and hands all of them to one method of the repository, which replaces them if the item
is still there and still its own. Whoever reads a gist gets the old one or the new one, never parts of both. Errors follow the rules for a new item
([research R6](./research.md#r6-reprocessing)).

**The page**: the picture leaves `GistHead`, so that the line can stand between title and picture on a phone. A part of its own shows the tags and
measures how many fit. "Saved" moves into the open part. The end of the gist gets "Reprocess" with its state.

### One place for each rule

| Rule | Place |
|---|---|
| What a valid tag is, and when two are the same | `TagRules` in the core, without I/O |
| Which tags of the library are sent | `LibraryTags` in the core, without I/O |
| Replacing a gist as a whole | one method of `ItemRepository` |
| Who may write the reprocessing fields | the repository and the queue; `UpdateAsync` leaves them out |
| How often a provider error is tried again within a step | taken out of `SuggestionService`, used by both |
| How many tags a layout shows | one table in the interface |

## Project Structure

### Documentation (this feature)

```text
specs/005-gist-tags/
├── spec.md
├── plan.md                        # This file
├── research.md                    # Decisions and trials
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── prompts.md                 # The tag step
│   ├── tags-output.schema.json    # Built into the app
│   ├── api.md
│   ├── ui.md
│   └── configuration.md
├── checklists/
│   ├── requirements.md
│   └── validation.md              # What was measured and gone through by hand
└── tasks.md                       # Made by /speckit-tasks
```

### Source Code (repository root)

```text
src/Winnow.Core/
├── Tags/                          # new: GistTag, TagRules, LibraryTags, TagsPrompt, TagMaker, TagService
├── Gists/                         # Gist with its tags; Prompts/tags.system.txt
├── Items/                         # Item: reprocessing fields; ReprocessService (request), Reprocessor (work); ItemProcessor: tag step
├── Taste/SuggestionService.cs     # Also judges a gist that is not stored yet
└── Llm/                           # Trying again after a temporary error, shared
src/Winnow.Infrastructure/
├── Persistence/                   # Table, ReplaceGist, claim for reprocessing, leaving a removed gist without tags; two migrations
├── Processing/ProcessingWorker.cs # Third kind of work
└── Llm/LlmTaskResolver.cs         # Optional task "tags"
src/Winnow.Web/Api/                # reprocess endpoint, three fields of Gist
ui/src/gist/                       # GistHead, GistPage, Suggestion, Basis; new: Tags.vue, tags.ts (how many fit), ReprocessGist.vue
evals/Winnow.Evals/                # --tags, tag-samples.json
tests/                             # In the projects that exist
Dockerfile, .dockerignore          # The new schema file
```

**Structure Decision**: The existing projects stay as they are. Tags get a folder in the core, as taste has one.

## Order of work

| Step | Content | Done when |
|---|---|---|
| 1. Base | Table and columns, `TagRules`, the shared retry | Migrations pass on both databases, also from v0.4.0 with data |
| 2. US1, making | Tag step, API field with `openapi.yaml`, configuration | A new video has tags; without an answer it is finished without |
| 3. US1, showing | The line under the title, tags, "Best for" and "Saved" in the open part | Its scenarios and SC-001, SC-002 pass in three engines |
| 4. US2 | Library tags in the prompt, same spelling | Its scenarios pass; evaluation meets SC-003 and SC-004 |
| 5. US3 | Request with `openapi.yaml`, worker, replacing, button and states | Its scenarios and SC-006 pass, with a restart and a failure at each step |
| 6. Finish | Documents, notes in earlier specs, all layouts and states, release notes | [Quickstart](./quickstart.md) passes as a whole |

**Documents to change**: `README.md`; `docs/configuration.md`, `docs/deployment.md`; `openapi.yaml` in 001; notes in 001 (FR-012b, assumption about
reprocessing), 003 (prompt tasks, API) and 004 (User Story 1, FR-017, FR-019, `contracts/ui.md`); `docs/backlog.md`.

## Risks

| Risk | What we do |
|---|---|
| Real videos share fewer tags than the invented ones | Evaluation with pairs written before the first run; the prompt is a text file and easy to change. A later spec can join tags |
| In a library of more than 300 tags, a fitting one is not among those sent | The most used ones always get in. The evaluation checks it with a large library; the limit is one constant |
| Gists made at the same time get two words or spellings for one subject | Accepted by the owner for now. A spelling is still found by its key. If it becomes a problem: make tags one gist at a time, or join tags |
| The model for tags is slow or does not answer | The step ends after 30 seconds, and the gist is finished without tags |
| Another model gives worse tags | `tags` can use a model of its own. Rules in code hold for any model |
| A worker with an old copy of an item undoes a request or a result | Fields that `UpdateAsync` never writes; the replacing transaction checks the lease. Tests for each order of events |
| Tags jump when the page is measured | Measured before the first paint, and again only when the width, the font or the tags change |
| A new gist arrives while the old one is read | Same rules and tests as for live changes in 004. If the key point being read is gone, the page keeps its scroll position |

## Complexity Tracking

| Addition | Why needed | Simpler alternative rejected because |
|---|---|---|
| A model step of its own for tags | The library's tags must not reach the step that writes the gist, and tags must not be able to fail it | A field in the gist step: cannot reuse tags without showing it the owner's interests |
| Four fields for reprocessing on the item | The old gist has to stay finished and readable, over restarts and failures | Back to `Queued`: the list shows it as unfinished, and the captions are fetched again |
| Measuring in the page how many tags fit | "+2" needs the number, and that depends on words, font and width | A fixed number: takes three rows with long tags at 360 and 768 px |

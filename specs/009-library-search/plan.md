# Implementation Plan: Search and Filter the Library

**Branch**: `009-library-search` | **Date**: 2026-12-31 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/009-library-search/spec.md`

## Summary

Above the list there is a field for words, the three verdicts, and the tags. What is typed or chosen makes the list shorter at once, and it stays
while gists are opened. Accents, marks and case do not matter, and a mistyped word finds what is spelt similarly.

The search runs in Winnow itself, over an index in memory that is made from the library and brought up to date before each search. So SQLite and
PostgreSQL give the same results, nothing new is stored, and there is no migration. Two operations are added to the HTTP API, and the interface uses
only these.

Everything uncertain was tried first ([research.md](./research.md)): the speed with 2,000 gists, the rules for similar spellings, what gets into the
log, and whether the controls fit the narrow column. That changed three rules in the spec, and turned the search into a POST.

## Technical Context

**Language/Version**: C# 14 / .NET 10; TypeScript 5.9 and Vue 3.5

**Primary Dependencies**: no new ones

**Storage**: nothing new, no migration. An index in the server's memory; the search of a tab in the browser's `sessionStorage`

**Testing**: xUnit for the rules without a database, for both databases, and for the API; Vitest for the search of a tab and for changes of the lists;
Playwright for .NET in three engines

**Target Platform**: as before: one container, and current browsers from 320 px wide

**Project Type**: Web application: JSON API and single-page app in one deployable

**Performance Goals**: 19 of 20 searches show their results within 1 second in a library of 2,000 gists (SC-002). Measured on the server: 0.4 to 16 ms
as a rule, 330 ms at worst, for a pasted paragraph

**Constraints**: what is searched for is in no log and not stored (FR-022). Same results with both databases (FR-023). 25 MB of memory for 2,000 gists

**Scale/Scope**: one owner, up to some thousand gists of about 1,900 characters

**LLM tasks**: none, and none are changed

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-checked after Phase 1 design.*

| Principle | Status | How the plan complies |
|---|---|---|
| I. Spec-Driven Development | ✅ | The spec was changed where the trials showed more (see below). Plan → tasks → implement |
| II. Simplicity & YAGNI (Single User) | ✅ with a reason | No package, table, service or setting. The index in memory is the one new thing to keep right: see Complexity Tracking. No saved searches, orders or other filters |
| III. Provider-Agnostic LLM Access | ✅ | No model is used |
| IV. Faithful Gists | ✅ | The line under a row shows the text of the gist as it is, with "…" where something is left out. Similar results are always called similar |
| V. Tested Core, Faked Models | ✅ | The rules are pure code with their own lists of examples. Each acceptance scenario gets a named test ([quickstart §2](./quickstart.md)) |
| VI. Owner's Data, Owner's Secrets | ✅ | Nothing leaves Winnow. The search is in no log and no address, and is deleted at sign-out. Both operations need the sign-in. Nothing new is stored, so what is kept stays exportable as before, and export stays in the [backlog](../../docs/backlog.md). Examples and pictures are invented |
| Tech constraints: mobile-first | ✅ | On a phone the search is one low row, and its filters are closed until they are wanted. Measured at 320 and 360 px |
| Tech constraints: long work does not block | ✅ | The index is built in the background at the start |
| Tech constraints: works over HTTP and behind any proxy | ✅ | Two more operations of the API, nothing else. What is searched for is in no address, so it is in no proxy's usual log |
| Tech constraints: LLM plans state tasks, no cost estimates | ✅ | None are used |

**Post-design re-check**: passes, with the one reason in Complexity Tracking.

**One rule of an earlier spec gets an exception**: the interface uses no browser storage (004). `search.ts` may now use `sessionStorage`, and no other
file may ([R8](./research.md#r8-where-the-search-is-kept)).

**What planning changed in the spec**

- A single letter with another word after it counts as a whole word, and single letters in a row count as one word (FR-002, FR-004). Otherwise "b b c"
  finds a large part of the library ([R3](./research.md#r3-what-counts-as-the-same-word)).
- For similar spellings, the beginnings of words count only from five typed letters on (FR-006). With four, up to 65 other words of the library were
  similar ([R4](./research.md#r4-similar-spellings)).
- The field takes 1,000 characters (edge case of the pasted paragraph).

## Design in short

**The rules** (`Winnow.Core/Search/`): pure code. `Folding` prepares a text, `TypedWords` reads what was typed, `Similar` compares two words,
`LibraryIndex` finds, and `Excerpt` makes the line under a row. They are written down in [contracts/matching.md](./contracts/matching.md).

**Keeping the index right** (`LibrarySearch`): before each search it asks `ISearchSource` for the state of all items, reads again what differs, and
searches one unchanging state. Entity Framework is only behind `ISearchSource`. A small background service starts the first reading.

**The API** ([contracts/api.md](./contracts/api.md)): `POST /api/v1/items/search` and `POST /api/v1/tags/search`. The rows come from `ItemViewLoader`,
as in the library, so they cannot differ from it.

**In the interface** ([contracts/ui.md](./contracts/ui.md)): `search.ts` has what is set in this tab. `useLibrary` gives the list for it, so the
column, the strip and the phone's page need no search of their own. `Library` stays the only place that changes lists. It now changes all that are
loaded, and asks the server whether a changed gist fits.

### One place for each rule

| Rule | Place |
|---|---|
| What counts as the same word | `src/Winnow.Core/Search/Folding.cs` |
| What is similar | `src/Winnow.Core/Search/Similar.cs` |
| Which texts of an item are searched, and in which order | `src/Winnow.Core/Search/SearchedText.cs` |
| Which items fit, and how many | `src/Winnow.Core/Search/LibraryIndex.cs` |
| When an entry is out of date | `src/Winnow.Core/Search/LibrarySearch.cs` |
| Which piece of a text a row shows | `src/Winnow.Core/Search/Excerpt.cs` |
| What is set, how long it is kept, and what clears it | `ui/src/library/search.ts` |
| What a change does to the lists, and what is announced | `ui/src/api/library.ts` |

## Project Structure

### Documentation (this feature)

```text
specs/009-library-search/
├── spec.md
├── plan.md                        # This file
├── research.md                    # Decisions and trials
├── data-model.md                  # The index, the search of a tab, the lists in the browser
├── quickstart.md                  # Tests, by hand
├── contracts/
│   ├── matching.md                # What fits
│   ├── api.md                     # Two operations
│   └── ui.md                      # Field, verdicts, tags, list, phone, strip
├── checklists/
│   ├── requirements.md
│   └── validation.md              # What was checked while it was built, and what came out
└── tasks.md                       # Made by /speckit-tasks
```

### Source Code (repository root)

```text
src/Winnow.Core/
├── Search/                                  # new: the files of the table above, and TypedWords.cs
└── Abstractions/ISearchSource.cs            # new
src/Winnow.Infrastructure/
├── Persistence/SearchSource.cs              # new: states, texts and verdicts, for both databases
├── Processing/SearchWarmUp.cs               # new: starts the first reading in the background
└── Persistence/PersistenceServiceCollectionExtensions.cs, InfrastructureServiceCollectionExtensions.cs
src/Winnow.Web/
├── Api/SearchEndpoints.cs                   # new
├── Api/Contracts/Dtos.cs                    # Requests and answers
└── Program.cs
specs/001-youtube-gist/contracts/openapi.yaml  # Two operations; the types of the interface are made from it
ui/src/
├── library/search.ts                        # new
├── library/LibrarySearch.vue, SearchFilters.vue, TagChoice.vue, NothingFound.vue   # new
├── library/LibraryList.vue, LibraryRow.vue, Strip.vue, AddLink.vue, arrived.ts
├── api/library.ts, queries.ts, types.ts     # All loaded lists; the list for what is set
├── main.ts                                  # Says when a gist is finished, also when no list is on the screen
├── layout/place.ts                          # The top of the list after a change
└── state/session.ts                         # Signing out deletes the search
ui/tests/                                    # search, library
tests/
├── Fixtures/                                # new: pairs of spellings, mistyped words
├── Winnow.TestSupport/                      # A larger invented library
├── Winnow.Core.Tests/Search/                # new
├── Winnow.Core.Tests/InterfaceSourceTests.cs   # The one file that may use sessionStorage
├── Winnow.Infrastructure.Tests/             # SearchSource in both databases, the same answers, 2,000 gists, the start
├── Winnow.Web.Tests/Search/                 # new: the two operations, the log
├── Winnow.E2E.Tests/Search/                 # new: files for each user story
└── Winnow.E2E.Tests/Interface/              # Every state, the keyboard, screen readers
scripts/container-smoke-test.sh              # One search in the container
```

**Structure Decision**: The rules are in `Winnow.Core`, because they need neither a database nor the web. The interface gets no second version of them.

## Order of work

| Step | Content | Done when |
|---|---|---|
| 1. Words on the server | Preparing, typed words, what fits exactly, the index and how it stays right, `items/search` with words | The list of spellings passes (SC-003), same answers from both databases, SC-002, nothing in the log |
| 2. US1, words | The field, number, "Clear", nothing found, failure | Its scenarios pass in three engines, SC-007 and SC-008, and **the owner has tried it with their own library** |
| 3. US2, verdicts | On the server and as a group of three; a row that does not fit any more | Its scenarios pass |
| 4. US3, tags | The same for tags and "Without tags"; `tags/search`; choosing and narrowing | Its scenarios pass |
| 5. US4, together | Kept in the tab, all layouts, the strip, changes from elsewhere, adding a video | Its scenarios, SC-005 and SC-006 pass |
| 6. US5, similar | The rule and its list of mistakes, the second list, the button, the headings | Its scenarios and SC-004 pass |
| 7. US6, why | The piece of text, and the line under a row | Its scenarios pass |
| 8. Finish | Accessibility, documents, notes in earlier specs, smoke test | [Quickstart](./quickstart.md) passes as a whole |

Each story brings its own part of the server and of the API with it, so that nothing is there that is not used, and US5 can be left out without touching
the others. Steps 3 and 4 need step 2 but not each other. Steps 5, 6 and 7 are built in this order after them.

**Documents to change**: `README.md` (what Winnow can do), `docs/deployment.md` (memory of the index), `docs/backlog.md` (what is left for later);
notes in 001 (FR-012b), 004 (User Story 2, FR-011, FR-025, `contracts/ui.md`), 005 (FR-018) and 008 (FR-009), as listed at the end of the spec.

## Risks

| Risk | What we do |
|---|---|
| A new place that writes changes a text without `UpdatedAt`, and the index stays old | A test for each way to change a gist. A note at `ISearchSource` and at `IItemRepository`. A restart always puts it right |
| Similar spellings show too much in a real library, because the trial had invented texts | They are only shown when nothing fits exactly, or when asked for. The owner looks at ten searches of their own before the release. US5 can be left out |
| The first search after a start on slow storage takes some seconds | The index is built in the background before. While waiting, the list says that it is loading |
| A much larger library | At 10,000 gists the measured numbers would grow to about 125 MB and 30 to 80 ms for a search, which is a rough estimate and not tried. Transcripts are not in the index |
| Changes that come in while a search is on its way | The rule that `Library` has for the whole list today, for each list. Tested with answers in the wrong order |
| On a phone the keyboard covers most of the list | While searching, the search is directly under the bar, so that the first result begins at 229 of about 370 visible px. Checked by hand on the owner's phone |

## Complexity Tracking

| What | Why it is needed | The simpler way, and why not |
|---|---|---|
| An index in memory that has to be kept up to date | Without it a search takes 1 to 6 seconds, and SC-002 allows one | The search of each database: different results (FR-023), no similar spellings without extensions, and "B.B.C." is not found by "bbc". Kept small: made from the library at any time, never stored, and checked before each search |

## Built differently than planned

| Planned | Built | Why |
|---|---|---|
| The rows of a search come from a query of the search | `IItemRepository.GetAsync(ids)`, and then `ItemViewLoader` as in the library | One way to make a row, for every list |
| Verdicts are a part of the index | `ISearchSource.GetVerdictsAsync`, asked only when a verdict is set | Which verdict counts can change without the item: another suggestion, or a rating. So it cannot be out of date |
| The interface asks in `items.ts` | In `queries.ts` | It belongs to the list, which is there |
| On a phone a button in the bar opens the search; elsewhere field, verdicts and "Tags" are always there | One low row in every layout, with the field and "Filters", which opens verdicts and tags | The owner tried it and wanted a small box that is always there, and the rest only on request (spec, "After the owner tried it") |
| The list says when a gist is finished | `main.ts` does, once, through `library.onOver` | A video that does not fit the search has no row, and its owner is told all the same |

Two things to know:

- A changed gist that belongs further down than the list is loaded is not asked about, because it comes with its page. Until then, the number can be
  one too low.
- The number of similar ones is only counted on while they are shown. Otherwise it is right again with the next search.

## Constitution Check after building

Checked on 2026-12-31 against version 1.4.0, with the code as it is built. Every principle still passes.

| Principle | What was looked at |
|---|---|
| I. Spec-Driven Development | What was built differently is in the table above. The notes in the specs 001, 004, 005 and 008 say what changed there |
| II. Simplicity & YAGNI | No new package, table, migration, service or setting. The index in memory is still the only new thing to keep right |
| III. Provider-Agnostic LLM Access | No model is asked |
| IV. Faithful Gists | The line under a row is a piece of the gist, letter by letter. 20,000 random texts were compared with what the search finds |
| V. Tested Core, Faked Models | Each acceptance scenario has a test with its name, and every line of the code is covered |
| VI. Owner's Data, Owner's Secrets | The log says how many gists the search knows, and never what is searched for. Tests look at the log, the addresses and the storage |
| Technical constraints | The walk through every state has the search in it, from 320 px on, in both colour schemes and three browsers |

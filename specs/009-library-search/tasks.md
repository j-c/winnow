---

description: "Task list for 009-library-search"
---

# Tasks: Search and Filter the Library

**Input**: Design documents from `/specs/009-library-search/`

**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md),
[contracts/matching.md](./contracts/matching.md), [contracts/api.md](./contracts/api.md), [contracts/ui.md](./contracts/ui.md),
[quickstart.md](./quickstart.md)

**Tests**: REQUIRED (constitution, Principle V). In each phase the test tasks come first and must fail before the implementation starts. T024 and
T045 check what is already built then, so they may pass at once. Acceptance tests are named `US{n}_S{m}_{Description}` after the scenario they prove.
Browser tests are in `tests/Winnow.E2E.Tests/Search/`, because earlier specs use the same numbers.

**Organization**: By user story: US1 (P1), US2 to US5 (P2), US6 (P3).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel with its neighbours (different files), once the tasks are done that "Inside the phases" names for it
- **[Story]**: The user story the task belongs to (US1–US6)
- Field rules are cited as `data-model.md Entity.field` and are not restated

## Path Conventions

From [plan.md](./plan.md#project-structure). "matching.md", "api.md" and "ui.md" are the three [contracts](./contracts). "The description of the API" is
`specs/001-youtube-gist/contracts/openapi.yaml`. `ui/src/api/schema.d.ts` is made from it by the build and is not in the repository.

## Rules for every task

- Everything stays on the branch `009-library-search` and is merged once, after the last task.
- No package, table, migration or setting is added. If a task seems to need one, stop and say so.
- What counts as the same word is decided in `src/Winnow.Core/Search/` only. The interface never decides whether something fits.
- What is searched for is in no log, no address, no message of an error, and nothing that is stored (FR-022).
- `ui/src/api/library.ts` stays the only file that changes lists, `ui/src/layout/place.ts` the only one that sets a scroll position, and
  `ui/src/library/search.ts` the only one that uses `sessionStorage`.
- Gists, tags and searches in tests are invented (FR-026). No default test calls a model or the network.
- Browser tests run in all engines of `WINNOW_BROWSERS`, and wait for a state and never for a time. After a change in `ui/`, build it first.
- What the tests of earlier specs expect changes only where a task says so.

---

## Phase 1: Setup

**Purpose**: A known starting point. The feature needs no new project, package or tool.

- [X] T001 Run `scripts/run-tests.sh` (with `WINNOW_TEST_POSTGRES` and all three engines) and `scripts/lint.sh` on the unchanged code, and record anything that already fails in `specs/009-library-search/checklists/validation.md`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: The server finds items by exact words, with both databases, and the API gives them out.

**⚠️ CRITICAL**: No user story starts before this phase is complete. `items/search` is never there without the test that nothing gets into the log (T009).

### Tests (write first)

- [X] T002 [P] Write an invented library that is always the same, of any size up to 2,000 gists, with verdicts, tags, gists without tags, accents, marks and several pages, in `tests/Winnow.TestSupport/InventedLibrary.cs`, for the tests of both databases, of the API and in browsers
- [X] T003 [P] Write at least 50 pairs of spellings into `tests/Fixtures/spellings.json` (SC-003), and test with them that each finds the other. Test every row of the tables in matching.md 1, "ς", "ı", invisible characters and the same result under a Turkish system language, in `tests/Winnow.Core.Tests/Search/FoldingTests.cs`
- [X] T004 [P] Tests for matching.md 2: only marks, single letters in a row, a single letter before another word, the same word twice, "C#" beside "C", 1,000 characters, in `tests/Winnow.Core.Tests/Search/TypedWordsTests.cs`
- [X] T005 [P] Tests for matching.md 3 and 5, without verdicts and tags: rules a, b and c; no fit across two texts; every text that is searched, and each that is not (filler, transcript, notes, reason); an item that is not done; words in different places and in any order; newest first; one entry replaced, added and removed, in `tests/Winnow.Core.Tests/Search/LibraryIndexTests.cs`
- [X] T006 [P] Tests for data-model.md "Rules of the index" with a source made for the test: only what differs is read again, for each part of the state; two searches at once build it once; a search that runs while a new state comes in sees one state; a reading that fails is tried again by the next search; nothing of a text is in the log, in `tests/Winnow.Core.Tests/Search/LibrarySearchTests.cs`
- [X] T007 [P] Tests in SQLite and PostgreSQL for each row of the table in research.md R2, that a deleted item is never read, and that both databases give the same answers for the same library (FR-023), in `tests/Winnow.Infrastructure.Tests/Persistence/SearchPersistenceTests.cs`
- [X] T008 [P] Tests for `searchItems` with `words`, `item`, `cursor` and `limit`: every row of api.md "Errors" that belongs to them; the same rows as in `listItems`; every page once and in order; the number; none of the fields gives the whole library; `listItems` is unchanged, in `tests/Winnow.Web.Tests/Search/ItemSearchTests.cs`
- [X] T009 [P] Tests that a word is nowhere in the log and in no answer about an error, with a right request, a wrong one, a broken body and a failing database; that nothing is stored; and that no model is called (FR-008, FR-022), in `tests/Winnow.Web.Tests/Search/PrivacyTests.cs`
- [X] T010 [P] Test SC-002 with 2,000 gists of T002 in both databases: 19 of 20 searches with one, two and many words within half a second on the server, also right after a gist was changed, in `tests/Winnow.Infrastructure.Tests/Persistence/SearchSpeedTests.cs`
- [X] T079 [P] Tests that Winnow answers while the index is built at the start, that a search in that time gets the right answer, and that a failure is only logged, without any text, in `tests/Winnow.Infrastructure.Tests/Processing/SearchWarmUpTests.cs`

### Implementation

- [X] T011 [P] Prepare a text in `src/Winnow.Core/Search/Folding.cs` (T003)
- [X] T012 Read what was typed in `src/Winnow.Core/Search/TypedWords.cs` (T004)
- [X] T013 Name the texts of an item that are searched, and their order, in `src/Winnow.Core/Search/SearchedText.cs`, and find by exact words in `src/Winnow.Core/Search/LibraryIndex.cs`: `data-model.md Entry of the index.ID`, `data-model.md Entry of the index.Words in order` and `data-model.md Entry of the index.Joined forms` (T005)
- [X] T014 Bring the index up to date before each search in `src/Winnow.Core/Search/LibrarySearch.cs`, by `data-model.md Entry of the index.State it was read in`, with what it needs from a database in `src/Winnow.Core/Abstractions/ISearchSource.cs`. Say there and in `src/Winnow.Core/Abstractions/IItemRepository.cs` that a change of a text has to change `UpdatedAt` (T006)
- [X] T015 Read states and texts for both databases in `src/Winnow.Infrastructure/Persistence/SearchSource.cs`, and register it in `src/Winnow.Infrastructure/Persistence/PersistenceServiceCollectionExtensions.cs` (T007, T010)
- [X] T016 Build the index in the background at the start, in `src/Winnow.Infrastructure/Processing/SearchWarmUp.cs`, registered in `src/Winnow.Infrastructure/InfrastructureServiceCollectionExtensions.cs`. Winnow answers meanwhile, and a failure only gets a line in the log (T006, T079)
- [X] T017 Add `searchItems` with `words`, `item`, `cursor`, `limit`, `items`, `nextCursor` and `found.exact` to `specs/001-youtube-gist/contracts/openapi.yaml`, `src/Winnow.Web/Api/SearchEndpoints.cs`, `src/Winnow.Web/Api/Contracts/Dtos.cs` and `src/Winnow.Web/Program.cs`, with the rows from `src/Winnow.Web/Api/ItemViewLoader.cs` (T008, T009)

**Checkpoint**: Any client of the API can find a gist by its words. The interface is unchanged.

---

## Phase 3: User Story 1 - Find a gist by words that I remember (Priority: P1) 🎯 MVP

**Goal**: The owner types above the list, and the list has only what fits.

**Independent Test**: In a library of several pages, search for a word from the title of an old gist, for one from its TL;DR, and for one that is written
with accents and full stops. The gist is found each time without scrolling.

### Tests for User Story 1 (write first)

- [X] T018 [P] [US1] Tests without a browser for what is set: when words count as set, 1,000 characters, sent 150 ms after the last letter, "Clear", open and closed on a phone, in `ui/tests/search.test.ts`
- [X] T019 [P] [US1] Tests for several loaded lists: a changed item is replaced in each; one that is not in a found list does not come in at the top; a deleted one goes everywhere and the number goes down; an answer on its way undoes nothing in either list; the row of a found gist is there at once when it is opened, in `ui/tests/library.test.ts`
- [X] T020 [P] [US1] Write the common base of the browser tests in `tests/Winnow.E2E.Tests/Search/SearchTest.cs`: the library of T002, typing, choosing, reading rows and number, and answers that the test holds back
- [X] T021 [P] [US1] Browser tests `US1_S1` to `US1_S8` on a phone and on a desktop, older results while scrolling, an empty library without a field (FR-016), and a pasted link to a video that is searched for and never added, in `tests/Winnow.E2E.Tests/Search/US1_WordsTests.cs`
- [X] T022 [P] [US1] Browser tests `US1_S9` and every row of ui.md "On a phone": the cursor in the field, the search directly under the bar with many, one and no result, the first result above a keyboard of 270 px; SC-008 with the search closed and open, in `tests/Winnow.E2E.Tests/Search/US1_PhoneTests.cs`
- [X] T023 [P] [US1] Browser tests for answers: in the wrong order, late, failed and "Try again" with the words still there; the focus stays in the field; the number is said once, a second after the last letter; Back does not go through letters (FR-017, FR-025), in `tests/Winnow.E2E.Tests/Search/AnswersTests.cs`
- [X] T024 [P] [US1] Test SC-007 with a database as v0.8.0 leaves it, and with the older ones of `tests/Winnow.Infrastructure.Tests/Persistence/V010Seed.cs` and `V021Seed.cs`: each gist is found by a word of its title and one of its TL;DR, and nothing is reprocessed, in `tests/Winnow.Infrastructure.Tests/Persistence/SearchAfterUpdateTests.cs`

### Implementation for User Story 1

- [X] T025 [P] [US1] Keep what is set in `ui/src/library/search.ts`, in memory for now: `data-model.md The search of a tab.words` and `data-model.md The search of a tab.open on a phone` (T018)
- [X] T026 [US1] Give the list for what is set in `ui/src/api/queries.ts`, beside the whole library as in data-model.md "Lists in the browser", with the call in `ui/src/api/items.ts` and its types in `ui/src/api/types.ts`. Let `ui/src/library/StartPlace.vue` ask the whole library (T019, T023)
- [X] T027 [US1] Change all loaded lists in `ui/src/api/library.ts`. A found list only replaces and removes (T019)
- [X] T028 [US1] Build the field, the line with the number, and "Clear" in `ui/src/library/LibrarySearch.vue`, and "No gist fits this search." in `ui/src/library/NothingFound.vue`, with the words of ui.md (T021)
- [X] T029 [US1] Put them at the top of the list in `ui/src/library/LibraryList.vue`, with loading, failure and polite number, and start at the top after a change through `ui/src/layout/place.ts` (T021, T023)
- [X] T030 [US1] Add the button for a phone to `ui/src/layout/TopBar.vue`, and the place of the search under the field for a link to `ui/src/library/ListColumn.vue` (T022)
- [X] T031 [US1] Let the owner try a copy of the branch with their own library, in the way they choose, and look at the layout. Write what happened into `specs/009-library-search/checklists/validation.md`, without titles, words or names of hosts. Correct the spec first if something has to be different

**Checkpoint**: Every gist can be found by its words. This is the first state that is of use.

---

## Phase 4: User Story 2 - Show only the gists of a verdict (Priority: P2)

**Goal**: One press on Watch, Skim or Skip leaves only these.

**Independent Test**: In a library with all three verdicts, some of them corrected by the owner, choose each verdict and compare the list with what the
rows showed before.

### Tests for User Story 2 (write first)

- [X] T032 [P] [US2] Tests in both databases that the verdict is the one that the row shows: only suggested, corrected, rated without a suggestion, neither, suggested again, a suggestion for an earlier gist, not done, in `tests/Winnow.Infrastructure.Tests/Persistence/SearchVerdictTests.cs`
- [X] T033 [P] [US2] Tests for `verdicts` in `searchItems`: one, two, all, none, unknown, twice the same; together with words; a rating counts for the very next search, in `tests/Winnow.Web.Tests/Search/VerdictSearchTests.cs`
- [X] T034 [P] [US2] Browser tests `US2_S1` to `US2_S5`, the verdicts in the line of ui.md "What is set", and that a rated gist keeps its row and its place in the number until the search is changed (FR-019), in `tests/Winnow.E2E.Tests/Search/US2_VerdictTests.cs`

### Implementation for User Story 2

- [X] T035 [US2] Read the verdicts with the states in `src/Winnow.Core/Abstractions/ISearchSource.cs` and `src/Winnow.Infrastructure/Persistence/SearchSource.cs`, and let them decide in `src/Winnow.Core/Search/LibrarySearch.cs` (T032)
- [X] T036 [US2] Add `verdicts` to `specs/001-youtube-gist/contracts/openapi.yaml`, `src/Winnow.Web/Api/SearchEndpoints.cs` and `src/Winnow.Web/Api/Contracts/Dtos.cs` (T033)
- [X] T037 [US2] Add the group of three to `ui/src/library/LibrarySearch.vue` and `data-model.md The search of a tab.verdicts` to `ui/src/library/search.ts` (T034)

**Checkpoint**: Words and verdicts work, alone and together.

---

## Phase 5: User Story 3 - Show only the gists of a tag (Priority: P2)

**Goal**: The owner sees which tags there are and how often, and chooses from them.

**Independent Test**: In a library with invented tags, choose one from the offered tags, then a second one, and compare the list and the numbers with the
gists that have them. Find the gists without tags.

### Tests for User Story 3 (write first)

- [X] T038 [P] [US3] Tests for tags in the index: all of the chosen, the same tag in another spelling (005 FR-006), "Without tags", numbers and order, narrowing by matching.md 3, an item that is not done, in `tests/Winnow.Core.Tests/Search/TagsOnOfferTests.cs`
- [X] T039 [P] [US3] Tests for `tags` and `untagged` in `searchItems`, and for `searchTags` with every field but `match`: every row of api.md "Errors" for them, `total` beyond `limit`, `untagged` not changed by `like`, the chosen ones among them; and that no tag gets into the log, in `tests/Winnow.Web.Tests/Search/TagSearchTests.cs`
- [X] T040 [P] [US3] Browser tests `US3_S1` to `US3_S5` and every rule of ui.md "Tags": the height of a label and the area to press, open after a choice, the chosen ones first, one whose last gist was deleted that stays set with 0, half a row that shows that there is more, more than 50, nothing fits, no tag in the library, Escape, and the focus after a tag was removed, in `tests/Winnow.E2E.Tests/Search/US3_TagsTests.cs`

### Implementation for User Story 3

- [X] T041 [US3] Add `data-model.md Entry of the index.Tags`, the filter and the tags on offer to `src/Winnow.Core/Search/LibraryIndex.cs`, `src/Winnow.Core/Search/LibrarySearch.cs` and `src/Winnow.Infrastructure/Persistence/SearchSource.cs` (T038)
- [X] T042 [US3] Add `tags`, `untagged` and `searchTags` to `specs/001-youtube-gist/contracts/openapi.yaml`, `src/Winnow.Web/Api/SearchEndpoints.cs` and `src/Winnow.Web/Api/Contracts/Dtos.cs` (T039)
- [X] T043 [US3] Add `data-model.md The search of a tab.tags` and `data-model.md The search of a tab.without tags` to `ui/src/library/search.ts`, and the tags on offer to `ui/src/api/queries.ts` and `ui/src/api/library.ts`, which reads them again after a change. Ask once with a limit of 1 when the search appears, to know whether "Tags" is shown (T040)
- [X] T044 [US3] Build the choice in `ui/src/library/TagChoice.vue`, with flat labels as in ui.md "Tags", and put it and the chosen tags into `ui/src/library/LibrarySearch.vue` (T040)

**Checkpoint**: All three ways work.

---

## Phase 6: User Story 4 - Narrow it down, read, and come back (Priority: P2)

**Goal**: The three ways work together, and a search lasts until the owner ends it.

**Independent Test**: In each of the four layouts, set words, a verdict and a tag, open two of the results one after the other, turn or resize the window
in between, reload the page, and then clear everything at once.

### Tests for User Story 4 (write first)

- [X] T045 [P] [US4] Test SC-005: every combination of verdicts, up to two tags, "Without tags" and a word, over several pages, compared with a second, simple way to decide; the rows, the number and the tags on offer, in `tests/Winnow.Web.Tests/Search/EveryCombinationTests.cs`
- [X] T046 [P] [US4] Tests for keeping the search: every field that is kept, a value that cannot be read, gone after "Clear" and after signing out, in `ui/tests/search.test.ts`
- [X] T047 [P] [US4] Tests for every row of ui.md "When something changes" that belongs to lists: asked for by its ID, in at its place and not at the top, the number up once, asked again when it changes meanwhile, an answer for an earlier search dropped; and a finished video is announced once, also when no list shows it, in `ui/tests/library.test.ts`
- [X] T048 [P] [US4] Browser tests `US4_S1` and `US4_S6`, and the focus after ×, "Clear" and "Clear the search", on a phone and elsewhere, in `tests/Winnow.E2E.Tests/Search/US4_TogetherTests.cs`
- [X] T049 [P] [US4] Browser tests `US4_S2`, `US4_S3` and `US4_S5` in the four layouts, SC-006 with ten results, a row that does not fit any more and is gone after loading again (`US2_S5`), a gist in a new tab without a search, and signing out and in again (FR-017, FR-019, FR-022), in `tests/Winnow.E2E.Tests/Search/US4_ComeBackTests.cs`
- [X] T050 [P] [US4] Browser tests `US4_S4` and every rule of ui.md "The strip on a tablet", also in the dialog, in `tests/Winnow.E2E.Tests/Search/US4_StripTests.cs`
- [X] T051 [P] [US4] Browser tests `US4_S7`, sharing, a link that is known already, and the browser button beside a second tab (FR-020); a gist that gets finished, reprocessed and deleted during a search, the rows on the screen that do not move, the focus on the next row after deleting; the open gist that does not fit, and a video that plays on (FR-018, FR-019), in `tests/Winnow.E2E.Tests/Search/US4_ChangesTests.cs`

### Implementation for User Story 4

- [X] T052 [US4] Keep the search in the tab in `ui/src/library/search.ts`, with nothing written while nothing is set, and delete it in `ui/src/state/session.ts` at sign-out. Allow `sessionStorage` for this one file in `tests/Winnow.Core.Tests/InterfaceSourceTests.cs`, with the reason of research.md R8 (T046, T049)
- [X] T053 [US4] Ask in `ui/src/api/library.ts` whether something new fits, and put it in at its place. Move the announcing of finished and failed videos there from `ui/src/library/LibraryList.vue` (T047, T051)
- [X] T054 [US4] Show the number and the sign at the button of `ui/src/library/Strip.vue` (T050)
- [X] T055 [US4] Clear the search when a video was added, in `ui/src/library/AddLink.vue` and `ui/src/library/arrived.ts`, and close it on a phone (T051)
- [X] T056 [US4] Correct in `ui/src/library/LibrarySearch.vue` and `ui/src/layout/place.ts` what T048 and T049 find: where the focus goes, and the place in the results

**Checkpoint**: The search can be used for everything that the spec wants, apart from mistyped words.

---

## Phase 7: User Story 5 - Find it although I mistyped (Priority: P2)

**Goal**: A mistyped word finds what is spelt similarly, and nobody takes it for an exact result.

**Independent Test**: Search with a missing, an additional, a wrong and two swapped letters. The gist is found each time and marked as similar. Then
search for a word that is spelt correctly, and find no similar ones among the results.

### Tests for User Story 5 (write first)

- [X] T057 [P] [US5] Write at least 50 mistyped words into `tests/Fixtures/mistyped.json` (SC-004), and test with them. Test every row of the table in matching.md 4 at its limits, beginnings, digits, "+" and "#", and that no item is exact and similar at once, in `tests/Winnow.Core.Tests/Search/SimilarTests.cs`
- [X] T058 [P] [US5] Tests for `match` in both operations and for `found.similar`: older ones of each list, both numbers in every answer, `item`, together with verdicts and tags, in `tests/Winnow.Web.Tests/Search/SimilarSearchTests.cs`
- [X] T059 [P] [US5] Browser tests `US5_S1` to `US5_S4`, every row of the table "The number" in ui.md, the focus on the heading after the button, similar ones gone after a change of the search, and in the strip, in `tests/Winnow.E2E.Tests/Search/US5_SimilarTests.cs`

### Implementation for User Story 5

- [X] T060 [US5] Compare two words in `src/Winnow.Core/Search/Similar.cs`, and find similar items in `src/Winnow.Core/Search/LibraryIndex.cs` and `src/Winnow.Core/Search/LibrarySearch.cs` (T057)
- [X] T061 [US5] Add `match` and `found.similar` to `specs/001-youtube-gist/contracts/openapi.yaml`, `src/Winnow.Web/Api/SearchEndpoints.cs` and `src/Winnow.Web/Api/Contracts/Dtos.cs` (T058)
- [X] T062 [US5] Add `data-model.md The search of a tab.similar ones wanted` to `ui/src/library/search.ts`, the second list to `ui/src/api/queries.ts` and `ui/src/api/library.ts`, and the button, the headings and the numbers to `ui/src/library/LibraryList.vue`, `ui/src/library/LibrarySearch.vue` and `ui/src/library/Strip.vue` (T059)

**Checkpoint**: A typing mistake does not hide a gist any more.

---

## Phase 8: User Story 6 - See why a gist was found (Priority: P3)

**Goal**: A row that does not show the word says where it is.

**Independent Test**: Search for a word that is only in a tag, one that is only in a key point, and one that is in the title. The first two rows say where
it is, and the third looks as always.

### Tests for User Story 6 (write first)

- [X] T063 [P] [US6] Tests for every rule of matching.md 6: a tag with all missing words, the text with most of them, the first among equals, 20 and 120 characters, "…", a very long word, the marked word for "bbc" in "B.B.C.", for a beginning and for a similar one, and places counted in UTF-16 with an emoji before the word, in `tests/Winnow.Core.Tests/Search/ExcerptTests.cs`
- [X] T064 [P] [US6] Tests for `matches`: only for rows of this page that need it, none without words, the same in both lists, and the text as it is in the gist, in `tests/Winnow.Web.Tests/Search/WhyFoundTests.cs`
- [X] T065 [P] [US6] Browser tests `US6_S1` to `US6_S3`: at most two lines, the marked word visible at 320 px, not by colour alone, text with markup shown as text, and the line still there after the row was changed, in `tests/Winnow.E2E.Tests/Search/US6_WhyTests.cs`

### Implementation for User Story 6

- [X] T066 [US6] Choose the piece and its marks in `src/Winnow.Core/Search/Excerpt.cs`, for the gists of one page, which `src/Winnow.Core/Search/LibrarySearch.cs` reads for it (T063)
- [X] T067 [US6] Add `matches` to `specs/001-youtube-gist/contracts/openapi.yaml`, `src/Winnow.Web/Api/SearchEndpoints.cs` and `src/Winnow.Web/Api/Contracts/Dtos.cs` (T064)
- [X] T068 [US6] Show the line in `ui/src/library/LibraryRow.vue`, given by `ui/src/library/LibraryList.vue` from the page that has the row, so that a changed row keeps it (T065)

**Checkpoint**: All six stories work.

---

## Phase 8a: After the owner tried it

**Goal**: One small field that is always there, with one button for verdicts and tags. It replaces what T022, T030, T037, T044 and T055 say about a
button on a phone, about "Tags" and about closing the search.

**Independent Test**: Scroll far down in each layout: the field is still there. Press "Filters", choose a verdict and a tag, press it again: both can be
seen, and be taken away, in the line with the number.

- [X] T081 Write the change into `specs/009-library-search/spec.md` (US1 scenario 9, FR-020, FR-024, FR-024a, SC-008) and `specs/009-library-search/contracts/ui.md`, and correct the other documents
- [X] T082 [P] [US1] Bring the tests without a browser up to date: filters open and closed, what counts as filtering, `clear` and `end`, in `ui/tests/search.test.ts` (T081)
- [X] T083 [US1] Browser tests `US1_S9`, SC-008 and the sizes of FR-024: always there, opened, closed, brought back, chosen things seen while closed, in `tests/Winnow.E2E.Tests/Search/US1_RowTests.cs`, which replaces `US1_PhoneTests.cs` (T081)
- [X] T084 [US1] Bring the other browser tests of the search up to date, in `tests/Winnow.E2E.Tests/Search/`, and those of spec 004 that walk through it: `EveryStateTest.cs`, `SizesTests.cs`, `US6_KeyboardTests.cs`, `US6_ScreenReaderTests.cs` in `tests/Winnow.E2E.Tests/Interface/` (T081)
- [X] T085 [US1] Build the row in `ui/src/library/LibrarySearch.vue` and the filters in `ui/src/library/SearchFilters.vue`, make `ui/src/library/TagChoice.vue` smaller, and take the button out of `ui/src/layout/TopBar.vue` (T082, T083)

**Checkpoint**: The search takes one low row, and everything of US1 to US6 works from there.

---

## Phase 9: Polish & Cross-Cutting Concerns

**Purpose**: Every rule for every state, the documents, and the checks before a release.

- [X] T069 Add every state of the search to the walk through everything in `tests/Winnow.E2E.Tests/Interface/EveryStateTest.cs`: open, tags open, everything set, nothing found, only similar ones, both lists, failure, and the strip. With it the checks of sizes and accessibility cover them (FR-024, SC-009). Correct what they find
- [X] T070 [P] Tests with the keyboard alone for ui.md "Keyboard and screen readers", in `tests/Winnow.E2E.Tests/Interface/US6_KeyboardTests.cs`
- [X] T071 [P] Tests for names, groups and what is said, in `tests/Winnow.E2E.Tests/Interface/US6_ScreenReaderTests.cs`
- [X] T072 [P] Extend SC-002 to verdicts, tags, similar ones and the line under a row, in `tests/Winnow.Infrastructure.Tests/Persistence/SearchSpeedTests.cs`
- [X] T080 [P] Measure SC-002 in the browser with 2,000 gists of T002, from the last letter or press to the rows, in `tests/Winnow.E2E.Tests/Search/SpeedTests.cs`
- [X] T073 [P] Say in `README.md` what can be searched and how, and in `docs/deployment.md` how much memory the index needs. Bring `docs/backlog.md` up to date
- [X] T074 [P] Add notes about what this feature changes, as listed at the end of spec.md, to `specs/001-youtube-gist/spec.md`, `specs/004-interface-rearchitecture/spec.md`, `specs/004-interface-rearchitecture/contracts/ui.md`, `specs/004-interface-rearchitecture/data-model.md`, `specs/005-gist-tags/spec.md` and `specs/008-add-from-youtube/spec.md`
- [X] T075 [P] Search once in the container in `scripts/container-smoke-test.sh`, and look that the word is not in its log
- [X] T076 Run `scripts/run-tests.sh`, `scripts/lint.sh`, `scripts/container-smoke-test.sh` and `scripts/secret-scan.sh`. Nothing is skipped, and no migration was added
- [ ] T077 Let the owner go through quickstart §3 with their own library. SC-001 is measured there, and whether the similar ones help. Write what happened into `specs/009-library-search/checklists/validation.md`, without titles or words
- [X] T078 Check the finished feature against the constitution, and add the result and anything that was built differently to `specs/009-library-search/plan.md`

---

## Dependencies & Execution Order

### Phases

- **Setup** (T001) → **Foundational** (T002–T017, T079) → **US1** (T018–T031) → the other stories → **After the owner tried it** (T081–T085) →
  **Polish** (T069–T078, T080)
- **US2** (T032–T037) and **US3** (T038–T044) need US1, but not each other.
- **US4** (T045–T056), **US5** (T057–T062) and **US6** (T063–T068) are built in this order after them. US4 joins the first three. T059 and T062 need the
  strip of US4 (T054), and T063 to T065 look at similar words (T060). Without US5, those parts are left out.

### Inside the phases

- Tests first, and they fail; then the rules, then the database, then the API, then the pages.
- T005 to T010 and T079 need T002. T012 needs T011. T013 needs T012. T014 needs T013. T015 and T016 need T014. T017 needs T015.
- T021, T022 and T023 need T020. T026 needs T017 and T025. T028 needs T026. T029 and T030 need T028. T031 needs T021 to T030.
- T036 needs T035. T037 needs T036. T042 needs T041. T043 needs T042. T044 needs T043.
- T053 needs T052. T056 needs T052 to T055.
- T061 needs T060. T062 needs T061. T067 needs T066. T068 needs T067.
- T082 to T084 need T081. T085 needs T082 and T083.
- T076 needs T069 to T075, T080, T084 and T085. T077 needs T076. T078 is the last one.
- Changed more than once, so one after the other: the description of the API, `SearchEndpoints.cs` and `Dtos.cs` (T017, T036, T042, T061, T067),
  `LibrarySearch.cs` (T014, T035, T041, T060, T066), `search.ts` (T025, T037, T043, T052, T062), `library.ts` (T027, T043, T053, T062),
  `LibrarySearch.vue` (T028, T037, T044, T056, T062).

### Parallel examples

- **Foundation**: T002, T003 and T004 together; then T005 to T010 and T079 together.
- **US1**: T018, T019, T020 and T024 together; then T021, T022 and T023; T025 beside them.
- **US2**: T032, T033 and T034 together.
- **US3**: T038, T039 and T040 together.
- **US4**: T045 to T051 together.
- **US5**: T057, T058 and T059 together.
- **US6**: T063, T064 and T065 together.
- **Polish**: T070 to T075 and T080 together.

---

## Implementation Strategy

**MVP**: Phases 1 to 3. Words are the only one of the three ways that works for every gist, and the owner can say early whether the place and the feel are
right.

**Then** verdicts and tags, which are small once the list for a search is there, and US4, which makes the three last. US5 and US6 come at the end, because
the search is of use without them. US5 is left out if the owner finds in T077 that it does more harm than good, and T060 to T062 are then taken out again.

**One release**: everything is merged together, unless the owner wants the words sooner. Then the merge after T031 needs T052, T053 and T055, and T069 to
T076 for what is there. Without them a search is gone after loading the page, and does not notice new videos.

**Where to stop and look**, and what only the owner can do:

| After | The owner |
|---|---|
| T031 | Tries the search by words with their own library, on the phone and on a large screen |
| T062 | Can already try ten mistyped words of their own |
| T077 | Goes through quickstart §3 before the release |

---

## Where each requirement is built and proven

| Requirement | Built | Proven |
|---|---|---|
| FR-001 | T013 | T005, T021 |
| FR-002 | T012, T013, T025 | T004, T005, T018, T021 |
| FR-003 | T011 | T003, T021 |
| FR-004 | T011, T012 | T003, T004, T021 |
| FR-005 | T011, T012 | T003, T004 |
| FR-006 | T060 | T057 |
| FR-007 | T061, T062 | T057, T058, T059 |
| FR-008 | T014, T015 | T007, T009, T024 |
| FR-009 | T035, T036, T037 | T032, T033, T034 |
| FR-010 | T041, T042 | T038, T039, T040 |
| FR-011 | T041, T042, T044 | T038, T039, T040 |
| FR-012 | T035, T041 | T045, T048 |
| FR-013 | T025, T037, T044 | T018, T034 |
| FR-014 | T017, T026 | T005, T008, T021 |
| FR-015 | T028, T037, T044, T054 | T034, T048, T050 |
| FR-016 | T028, T029 | T021 |
| FR-017 | T026, T029, T052, T056 | T023, T046, T049 |
| FR-018 | T027, T053 | T051 |
| FR-019 | T027, T053 | T019, T034, T047, T049, T051 |
| FR-020 | T055 | T051 |
| FR-021 | T066, T067, T068 | T063, T064, T065 |
| FR-022 | T014, T017, T052 | T006, T009, T039, T049, T075 |
| FR-023 | T015, T017, T036, T042, T061, T067 | T007, T008, T033, T039, T058, T064 |
| FR-024 | T028, T044, T085 | T069, T083, T084 |
| FR-024a | T085 | T049, T083 |
| FR-025 | T028, T029, T044, T056 | T023, T040, T048, T069, T070, T071 |
| FR-026 | T002, T003, T057 | T076 |
| SC-001 | T029 | T077 |
| SC-002 | T014, T016 | T010, T072, T079, T080 |
| SC-003 | T011 | T003 |
| SC-004 | T060 | T057 |
| SC-005 | T035, T041 | T045 |
| SC-006 | T052, T056 | T049 |
| SC-007 | T014 | T024 |
| SC-008 | T085 | T083 |
| SC-009 | T028, T044, T062, T068 | T069 |

| Scenario | Test |
|---|---|
| US1-S1 to US1-S8 | T021 |
| US1-S9 | T083 |
| US2-S1 to US2-S5 | T034 (S5 after loading again: T049) |
| US3-S1 to US3-S5 | T040 |
| US4-S1, US4-S6 | T048 |
| US4-S2, US4-S3, US4-S5 | T049 |
| US4-S4 | T050 |
| US4-S7 | T051 |
| US5-S1 to US5-S4 | T059 |
| US6-S1 to US6-S3 | T065 |

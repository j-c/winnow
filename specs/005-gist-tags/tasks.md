---

description: "Task list for 005-gist-tags"
---

# Tasks: Tags on Gists

**Input**: Design documents from `/specs/005-gist-tags/`

**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md),
[contracts/](./contracts/), [quickstart.md](./quickstart.md)

**Tests**: REQUIRED (constitution, Principle V). In each phase the test tasks come first and must fail before the implementation starts. Acceptance
tests are named `US{n}_S{m}_{Description}` after the scenario they prove. They are in `tests/Winnow.Web.Tests/Stories/Tags/` and
`tests/Winnow.E2E.Tests/Tags/`, because specs 001, 003 and 004 use the same numbers.

**Organization**: By user story: US1 (P1), US2 and US3 (P2).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependency on unfinished tasks)
- **[Story]**: The user story the task belongs to (US1–US3)
- Field rules are cited as `data-model.md Entity.field` and are not restated

## Path Conventions

From [plan.md](./plan.md#project-structure). `openapi.yaml` means the living contract in `specs/001-youtube-gist/contracts/` and changes in the same
commit as the endpoint, because a test compares the two. "ui.md", "api.md" and "prompts.md" are the files in [contracts/](./contracts/).

## Rules for every task

- Everything stays on one branch and is merged once, after the last task.
- No default test calls a real model or the network. Only T043 and T071 use a real model, with the key from `secrets/`, which is never printed.
- Tags, gists and libraries in tests, samples and pictures are invented (FR-027). No tag is written to a log (FR-025).
- Words, order and states come from ui.md. Data from the API is only shown as text.
- Browser tests run in all engines of `WINNOW_BROWSERS`, and wait for a state and never for a time.
- After a change in `ui/`, build it before the browser tests. Tests that need a database run on SQLite and PostgreSQL (`WINNOW_TEST_POSTGRES`).

---

## Phase 1: Setup

**Purpose**: A known starting point. The feature needs no new project, package or tool.

- [X] T001 Run `scripts/run-tests.sh` (with `WINNOW_TEST_POSTGRES` and all three engines) and `scripts/lint.sh` on the unchanged code, and record anything that already fails in `specs/005-gist-tags/checklists/validation.md`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Tags and the reprocessing fields can be stored, and both kinds of small model steps try again in the same way.

**⚠️ CRITICAL**: No user story starts before this phase is complete.

### Tests (write first)

- [X] T002 [P] Tests for the key of a tag: spaces, hyphens, dashes, capitals and compatibility forms give the same key, other words do not, an empty key and one of more than 30 characters are refused, and `GistTag` refuses values against its rules, in `tests/Winnow.Core.Tests/Tags/TagRulesTests.cs`
- [X] T003 [P] Tests on both databases: tags are stored and read in their order together with the gist, storing again replaces them, the same key twice on one gist is refused, deleting an item deletes them, and `UpdateAsync` with an older copy leaves all four reprocessing fields as they are, in `tests/Winnow.Infrastructure.Tests/Persistence/TagPersistenceTests.cs`
- [X] T004 [P] Change the upgrade tests: v0.4.0 has the same last migration as v0.2.1, so `V021Seed` stands for both. The migration `Tags` runs, every old row keeps every value, items are not being reprocessed, and gists have no tags, in `tests/Winnow.Infrastructure.Tests/Persistence/MigrationTests.cs` and `tests/Winnow.Infrastructure.Tests/Persistence/V021Seed.cs`
- [X] T005 [P] Tests for trying again within a step: only a temporary provider error, after 2 and 8 seconds on the clock, then the last error is returned; cancelling stops the wait, in `tests/Winnow.Core.Tests/Llm/ProviderRetryTests.cs`. `tests/Winnow.Core.Tests/Taste/SuggestionRetryTests.cs` stays as it is

### Implementation

- [X] T006 Add the tag (`data-model.md GistTag.GistItemId`, `data-model.md GistTag.Ordinal`, `data-model.md GistTag.Name`, `data-model.md GistTag.Key`) in `src/Winnow.Core/Tags/GistTag.cs`, the making of its key in `src/Winnow.Core/Tags/TagRules.cs`, and the tags of a gist in `src/Winnow.Core/Gists/Gist.cs` (T002)
- [X] T007 Add the fields `data-model.md Item.ReprocessState`, `data-model.md Item.ReprocessFailure`, `data-model.md Item.ReprocessAttempts` and `data-model.md Item.ReprocessAfter` in `src/Winnow.Core/Items/Item.cs` with `src/Winnow.Core/Items/ReprocessState.cs`, for now without the steps between the states
- [X] T008 Store both: table, indexes and columns in `src/Winnow.Infrastructure/Persistence/WinnowDbContext.cs`, a migration `Tags` for each provider in `src/Winnow.Infrastructure/Persistence/Sqlite/Migrations/` and `src/Winnow.Infrastructure/Persistence/Postgres/Migrations/`; saving tags, reading them with the gist, and an `UpdateAsync` that leaves out the four fields in `src/Winnow.Core/Abstractions/IItemRepository.cs`, `src/Winnow.Infrastructure/Persistence/ItemRepository.cs` and `tests/Winnow.TestSupport/InMemoryItemRepository.cs` (T003, T004)
- [X] T009 [P] Take the trying again out of `src/Winnow.Core/Taste/SuggestionService.cs` into `src/Winnow.Core/Llm/ProviderRetry.cs` and use it there, with the same waiting times and log line (T005)
- [X] T010 Give the step `tags` a script of its own in `tests/Winnow.TestSupport/FakeLlmClient.cs`, as the verdict has one: without a scripted answer it returns no tags, so that tests of other features need no word about them. Let `tests/Winnow.TestSupport/SeedExtensions.cs` seed a gist with tags

**Checkpoint**: All tests of today pass on a database with the new migration. Nothing is visible yet.

---

## Phase 3: User Story 1 - See the verdict and the tags right under the title (Priority: P1) 🎯 MVP

**Goal**: A new gist has 3 to 5 tags, and they stand beside the verdict directly under the title.

**Independent Test**: Submit a new video, open its gist in each of the four layouts, and find the verdict and tags under the title, with "Best for"
only after opening the line.

### Tests for User Story 1 (write first)

- [X] T011 [P] [US1] Tests for what is accepted from an answer, steps 1 to 4 of data-model.md "From the model's answer to tags": each reason to drop one, a tag that cannot be used does not cost the others; more than five, order kept, only one or two tags and none added, capitals in names and abbreviations become lower case, accents, nothing left, and the number of dropped ones without their text, in `tests/Winnow.Core.Tests/Tags/TagRulesTests.cs`
- [X] T012 [P] [US1] Tests for the request: title when known, TL;DR and key points in the form of prompts.md; never captions, channel, length, "Best for", additions, verdict, rating or taste description; English also when the gist is in another language; braces in a title stay text; one call, and no second one for a poor answer, in `tests/Winnow.Core.Tests/Tags/TagMakerTests.cs`
- [X] T013 [P] [US1] Tests for a new item: gist, verdict, tags in this order; finished without tags after an error, an empty answer, an unusable one and an unexpected exception (FR-008); a temporary error is tried twice more; a provider that does not answer ends the step after 30 seconds on the clock, tries included, which is not taken for a deleted item or a restart; after a restart only what is missing is made; deleted meanwhile leaves nothing, in `tests/Winnow.Core.Tests/Items/ItemProcessorTests.cs`. Lists of expected calls there get `tags`
- [X] T014 [P] [US1] Tests that the task `tags` falls back to `gist` and can have a provider and model of its own, in `tests/Winnow.Infrastructure.Tests/Llm/LlmTaskResolverTests.cs` and `tests/Winnow.Web.Tests/Configuration/ConfigurationTests.cs`
- [X] T015 [P] [US1] Tests for `Gist.tags` of api.md: in order, empty and not missing without tags, and no tags in the list, in ratings, in the check and in the taste export, in `tests/Winnow.Web.Tests/Api/DtoMapperTests.cs`, `tests/Winnow.Web.Tests/Api/ItemsApiTests.cs` and `tests/Winnow.Web.Tests/Api/TasteApiTests.cs`
- [X] T016 [P] [US1] Story tests `US1_S1` and `US1_S6`; the requests to `gist` and `verdict` are the same byte for byte with and without tags in the library (FR-009, SC-007); deleting a gist deletes its tags, also when its rating is kept, and submitting its video again makes new ones (FR-010), in `tests/Winnow.Web.Tests/Stories/Tags/US1_TagsTests.cs`, the deleting also on both databases in `tests/Winnow.Infrastructure.Tests/Persistence/RatingPersistenceTests.cs`
- [X] T017 [P] [US1] Tests that no tag is in the log, also when the step fails or drops some, and that tags go only to the provider of their task (FR-025), in `tests/Winnow.Web.Tests/Stories/Tags/PrivacyTests.cs`
- [X] T018 [P] [US1] Tests without a browser for how many tags are shown: the number of each layout, one fewer until they fit, never fewer than one, "+N" only when some are left out, in `ui/tests/tags.test.ts`
- [X] T019 [P] [US1] Browser tests `US1_S2`, `US1_S3`, `US1_S4`, `US1_S5` in each layout; nothing in the line moves and its height stays while saving (FR-016); no verdict, no tags (FR-017), a pending and a failed suggestion under the closed line; an unfinished and a failed item have no line; screen readers get the verdict, the list "Tags" and "2 more tags" (FR-018), in `tests/Winnow.E2E.Tests/Tags/US1_LineTests.cs`
- [X] T020 [P] [US1] Browser tests for the size of the closed line: at most two rows and no scrolling sideways at 360, 768, 1280, 1440 and 2560 px, also with "Close call" and five tags of 30 characters, wide letters and one long word (SC-002, FR-026); at least one tag always; the number follows a turned phone and a changed window; verdict and tags visible at 360 × 640 with a title of three lines (SC-001), in `tests/Winnow.E2E.Tests/Tags/US1_FitTests.cs`
- [X] T021 [US1] Change today's browser tests that expect "Best for" always, the line after the TL;DR or "Saved" in the closed line: `tests/Winnow.E2E.Tests/Interface/US1_ReadTests.cs`, `tests/Winnow.E2E.Tests/Interface/US1_RateTests.cs`, `tests/Winnow.E2E.Tests/Interface/US3_PlaceTests.cs`, `tests/Winnow.E2E.Tests/Interface/US6_ScreenReaderTests.cs`, `tests/Winnow.E2E.Tests/Interface/EverythingInEveryLayoutTests.cs`. Only these expectations change, and no test goes away

### Implementation for User Story 1

- [X] T022 [P] [US1] Add the prompt of prompts.md word for word as `src/Winnow.Core/Gists/Prompts/tags.system.txt`, name it in `src/Winnow.Core/Gists/PromptTemplates.cs`, and build `specs/005-gist-tags/contracts/tags-output.schema.json` into the app: `src/Winnow.Core/Winnow.Core.csproj`, `Dockerfile` and `.dockerignore`
- [X] T023 [US1] Implement what is accepted from an answer in `src/Winnow.Core/Tags/TagRules.cs` (T011)
- [X] T024 [US1] Implement the request in `src/Winnow.Core/Tags/TagsPrompt.cs` and the step in `src/Winnow.Core/Tags/TagMaker.cs`, for now with "(none yet)" as the library's tags (T012)
- [X] T025 [US1] Implement `src/Winnow.Core/Tags/TagService.cs`: read the gist, ask with `ProviderRetry`, all within 30 seconds, apply the rules, store; a failure is logged without any tag and never thrown on. Register it in `src/Winnow.Infrastructure/InfrastructureServiceCollectionExtensions.cs`
- [X] T026 [US1] Make the tags after the suggestion and before the item is finished, also after a restart, in `src/Winnow.Core/Items/ItemProcessor.cs` (T013)
- [X] T027 [P] [US1] Add `tags` to the optional tasks in `src/Winnow.Infrastructure/Llm/LlmTaskResolver.cs` (T014)
- [X] T028 [P] [US1] Delete the tags of a gist that is removed while its rating is kept, in the same transaction, in `src/Winnow.Infrastructure/Persistence/TasteRepository.cs` and `tests/Winnow.TestSupport/InMemoryTasteRepository.cs` (FR-010)
- [X] T029 [US1] Add `tags` to `Gist` in `src/Winnow.Web/Api/Contracts/Dtos.cs`, `src/Winnow.Web/Api/DtoMapper.cs` and `openapi.yaml` (T015, T016, T017)
- [X] T030 [P] [US1] Implement the numbers for the layouts and how many fit in `ui/src/gist/tags.ts` (T018)
- [X] T031 [US1] Build `ui/src/gist/Tags.vue`: the named list, "+N" with its words for screen readers, the look of ui.md, measured before the first paint and again when width, font or tags change
- [X] T032 [US1] Take the picture out of `ui/src/gist/GistHead.vue`, and give `ui/src/gist/GistPage.vue` the order of ui.md, with the picture after the line on a phone and after the title for an item without a gist. Change the blocks that keep the reading place to the new order
- [X] T033 [US1] Change `ui/src/gist/Suggestion.vue`: tags in the line, the messages about a suggestion directly under it, and in the open part "Best for", the reason, and "Your verdict" with "Saving…" and "Saved" above the buttons (T019, T020, T021). Then take pictures of the line, closed and open, in all four layouts with invented gists, outside the repository, for the owner to look at

**Checkpoint**: A new video gets tags, and its gist looks as asked for. Older gists show their verdict alone. This could be used as it is.

---

## Phase 4: User Story 2 - The same subject gets the same tag (Priority: P2)

**Goal**: Tags repeat, so that they can be used for searching and grouping later.

**Independent Test**: Submit two invented videos on one subject and one on another. The first two share a tag; the third shares none with them.

### Tests for User Story 2 (write first)

- [X] T034 [P] [US2] Tests for which library tags are sent (research R3): all up to 300, then those with a word of the gist or title first, then the most used ones; the same choice for the same library; alphabetical in the request, in `tests/Winnow.Core.Tests/Tags/LibraryTagsTests.cs`
- [X] T035 [P] [US2] Tests for the service: the library's spelling wins (data-model.md, step 5), and of two spellings the one that more gists have; the gist's own old tags do not count; the tags of all other gists do, whatever their language; a tag that no gist has any more is not sent (FR-007), in `tests/Winnow.Core.Tests/Tags/TagServiceTests.cs`
- [X] T036 [P] [US2] Tests on both databases for reading the library's tags with the number of gists, without one gist, and for finding all gists with a tag by its key, also with two spellings (FR-024), in `tests/Winnow.Infrastructure.Tests/Persistence/TagPersistenceTests.cs`
- [X] T037 [P] [US2] Story tests `US2_S1`, `US2_S2`, `US2_S3`, and two videos on one subject submitted together: both are finished with tags, and neither waits for the other, in `tests/Winnow.Web.Tests/Stories/Tags/US2_SameTagTests.cs`
- [X] T038 [P] [US2] Write `evals/Winnow.Evals/tag-samples.json` before the first run: at least ten invented pairs of gists on the same subject, by other makers and with other words, ten on unrelated subjects, all with titles, and a library of 1,000 invented tags with how often each is used (research R9)

### Implementation for User Story 2

- [X] T039 [P] [US2] Implement the choice in `src/Winnow.Core/Tags/LibraryTags.cs` (T034)
- [X] T040 [P] [US2] Read the library's tags in `src/Winnow.Core/Abstractions/IItemRepository.cs`, `src/Winnow.Infrastructure/Persistence/ItemRepository.cs` and `tests/Winnow.TestSupport/InMemoryItemRepository.cs` (T036)
- [X] T041 [US2] Send the chosen tags in `src/Winnow.Core/Tags/TagsPrompt.cs` and `src/Winnow.Core/Tags/TagMaker.cs`, and in `src/Winnow.Core/Tags/TagService.cs` take the library's spelling (T035, T037)
- [X] T042 [US2] Add the mode `--tags yes` in `evals/Winnow.Evals/TagEval.cs` and `evals/Winnow.Evals/Program.cs`: the pairs, alone and in the large library, with the figures of SC-004. In the normal mode make tags for each sample, print them beside the TL;DR, and check FR-001 to FR-004 as far as code can, in `evals/Winnow.Evals/EvalChecks.cs`
- [X] T043 [US2] Run both modes as in quickstart §3 and write the figures for SC-003 and SC-004 into `specs/005-gist-tags/checklists/validation.md`. Read all printed tags for SC-005, and give the owner the list to read too. If one is missed, change the prompt in `src/Winnow.Core/Gists/Prompts/tags.system.txt` and prompts.md together, and run again. After three changes, stop and show the owner the figures

**Checkpoint**: Two videos on one subject share a tag, and the figures of a real model are known.

---

## Phase 5: User Story 3 - Reprocess a gist (Priority: P2)

**Goal**: Any finished gist can be made again as a whole, and nothing is lost if that fails.

**Independent Test**: Reprocess a rated gist without tags. It gets tags and a new text, and keeps its rating and its place in the list. Then let a
reprocessing fail, and find the old gist untouched.

### Tests for User Story 3 (write first)

- [X] T044 [P] [US3] Tests for each step of the diagram in data-model.md and each one that is not allowed: request, claim, trying again, failing, finishing, in `tests/Winnow.Core.Tests/Items/ItemStateTests.cs`, and the shared rule for trying again in `tests/Winnow.Core.Tests/Items/RetryPolicyTests.cs`
- [X] T045 [P] [US3] Tests on both databases for the queue: two workers get one reprocessing once; not while a suggestion is pending; not before its time; the next due time; longer lease, expired lease and restart; an older copy of the item written in each order undoes neither request nor result, in `tests/Winnow.Infrastructure.Tests/Processing/ReprocessQueueTests.cs`
- [X] T046 [P] [US3] Tests on both databases for replacing a gist: all four parts of data-model.md or none; the old tags when there are no new ones; earlier suggestions no longer current; nothing happens when the item is gone, removed, or held by another worker; ratings, watched mark, transcript and times of the item stay, in `tests/Winnow.Infrastructure.Tests/Persistence/ReplaceGistTests.cs`
- [X] T047 [P] [US3] Tests for the work: from the stored captions and details, without the caption source (FR-020); today's model, language and taste; errors as in the table of research R6 for the gist, the verdict and the tags; three tries at most; nothing is stored before all is there, in `tests/Winnow.Core.Tests/Items/ReprocessorTests.cs`
- [X] T048 [P] [US3] Tests for asking: not found, not finished, once although asked twice, again after a failure, "Suggest again" does nothing meanwhile, and nothing starts unasked, also for a gist without tags (FR-022b), in `tests/Winnow.Core.Tests/Items/ReprocessServiceTests.cs`
- [X] T049 [P] [US3] Tests for the worker: a suggestion, then a submission that is due, then a reprocessing (FR-022a); deleting stops the work and nothing comes back, in `tests/Winnow.Infrastructure.Tests/Processing/WorkerWakeupTests.cs` and `tests/Winnow.Infrastructure.Tests/Processing/DeleteWhileProcessingTests.cs`
- [X] T050 [P] [US3] Tests for api.md: every answer of `POST /items/{id}/reprocess`, `reprocessState` and `reprocessFailure`, `/suggestion` while pending, the live message for asking, finishing and failing, and a gist read while it is replaced: the old one or the new one, never parts of both (FR-022), in `tests/Winnow.Web.Tests/Api/ItemsApiTests.cs` and `tests/Winnow.Web.Tests/Events/LiveEventsTests.cs`
- [X] T051 [P] [US3] Story tests `US3_S2` to `US3_S6`; stopped by a restart and failed at each step, every value of the old gist is the same (SC-006); with "Suggest again", a second press, a rating, deleting and submitting the same video in between, in each order, in `tests/Winnow.Web.Tests/Stories/Tags/US3_ReprocessTests.cs`
- [X] T052 [P] [US3] Browser tests `US3_S1` to `US3_S5` in each layout: the states of ui.md, "Suggest again" cannot be pressed meanwhile, one polite message at the end, what is unfolded stays unfolded, what is being read stays in its place, and the same place in the list, in `tests/Winnow.E2E.Tests/Tags/US3_ReprocessTests.cs`

### Implementation for User Story 3

- [X] T053 [US3] Implement the steps between the states of `data-model.md Item.ReprocessState` in `src/Winnow.Core/Items/Item.cs`, and let `src/Winnow.Core/Items/RetryPolicy.cs` count `data-model.md Item.ReprocessAttempts` too (T044)
- [X] T054 [US3] Implement asking, trying again later, failing and replacing as methods of their own in `src/Winnow.Core/Abstractions/IItemRepository.cs`, `src/Winnow.Infrastructure/Persistence/ItemRepository.cs` and `tests/Winnow.TestSupport/InMemoryItemRepository.cs`; a removed gist is no longer reprocessed: `src/Winnow.Infrastructure/Persistence/TasteRepository.cs` (T046)
- [X] T055 [US3] Extend claiming, due times, leases and the start after a restart in `src/Winnow.Core/Abstractions/IItemQueue.cs` and `src/Winnow.Infrastructure/Persistence/ItemQueue.cs` (T045)
- [X] T056 [P] [US3] Let `src/Winnow.Core/Taste/SuggestionService.cs` judge a gist that is not stored and return the suggestion or the error, with the same input as today, and do nothing on "Suggest again" while a gist is being reprocessed
- [X] T057 [P] [US3] Let `src/Winnow.Core/Tags/TagService.cs` make tags for a gist that is not stored
- [X] T058 [US3] Implement asking in `src/Winnow.Core/Items/ReprocessService.cs` and the work in `src/Winnow.Core/Items/Reprocessor.cs`, called through `src/Winnow.Core/Abstractions/IItemProcessor.cs`, and register both in `src/Winnow.Infrastructure/InfrastructureServiceCollectionExtensions.cs` (T047, T048)
- [X] T059 [US3] Add the third kind of work to `src/Winnow.Infrastructure/Processing/ProcessingWorker.cs` (T049)
- [X] T060 [US3] Read a gist again when its item changed meanwhile (data-model.md "Replacing a gist"), in `src/Winnow.Web/Api/ItemViewLoader.cs`. Add the endpoint and the two fields in `src/Winnow.Web/Api/ItemsEndpoints.cs`, `src/Winnow.Web/Api/Contracts/Dtos.cs`, `src/Winnow.Web/Api/DtoMapper.cs` and `openapi.yaml` (T050, T051)
- [X] T061 [US3] Build `ui/src/gist/ReprocessGist.vue` with the states of ui.md, the request in `ui/src/api/items.ts`, and its place beside "Delete" in `ui/src/gist/GistPage.vue`; "Suggest again" in `ui/src/gist/Basis.vue` and `ui/src/gist/Suggestion.vue` cannot be pressed meanwhile
- [X] T062 [US3] Send the two polite messages of ui.md in `ui/src/gist/GistPage.vue`, without the one about a new suggestion (T052)

**Checkpoint**: Older gists can get tags. All three stories work.

---

## Phase 6: Polish & Cross-Cutting Concerns

**Purpose**: Everything together in every layout, the documents, and the checks before a release.

- [X] T063 [P] Add tags, the open line and the three states of "Reprocess" to the tests that go through everything: `tests/Winnow.E2E.Tests/Interface/EverythingInEveryLayoutTests.cs`, `tests/Winnow.E2E.Tests/Interface/EveryStateTest.cs`, `tests/Winnow.E2E.Tests/Interface/SizesTests.cs`
- [X] T064 [P] Add the same to the accessibility check (light and dark) and to the keyboard tests: `tests/Winnow.E2E.Tests/Interface/US6_AccessibilityTests.cs`, `tests/Winnow.E2E.Tests/Interface/US6_KeyboardTests.cs`
- [X] T065 [P] Show that reading tags and reprocessing work through the API alone (FR-023), in `tests/Winnow.Web.Tests/Stories/Interface/US7_ApiTests.cs`
- [X] T066 [P] Write what [configuration.md](./contracts/configuration.md) lists into `docs/configuration.md` and `docs/deployment.md`, with the notes for the update from v0.4.0. Add tags and "Reprocess" to `README.md`
- [X] T067 [P] Add notes about what this feature changes: `specs/001-youtube-gist/spec.md` (FR-012b and the assumption about reprocessing), `specs/003-owner-taste/contracts/prompts.md` (the new task), `specs/003-owner-taste/contracts/api.md` (`/suggestion` while a gist is reprocessed), `specs/004-interface-rearchitecture/spec.md` (User Story 1, FR-017, FR-019) and `specs/004-interface-rearchitecture/contracts/ui.md`
- [X] T068 [P] Add to `docs/backlog.md` what the spec leaves for later: tags in other languages, different tags from gists made at the same time, own tags, joining and renaming, searching and grouping, reprocessing many gists, removing "Best for", and the question of "Suggest again" beside "Reprocess"
- [X] T069 Run `scripts/run-tests.sh`, `scripts/lint.sh`, `scripts/coverage.sh`, `scripts/container-smoke-test.sh` and `scripts/secret-scan.sh`. Every new line in `src/` is covered, or named under Complexity Tracking in `specs/005-gist-tags/plan.md`
- [X] T070 Start the image of v0.4.0 with an invented library, then the new image on the same volume: nothing is lost, no model is called, and one gist can be reprocessed (FR-022b). Write the result into `specs/005-gist-tags/checklists/validation.md`
- [X] T071 Go through quickstart §4 with a real model and public sample videos, apart from row 6, which is for the owner with a real phone, and note how long a video of about 60 minutes takes from submitting and from "Reprocess" (SC-007), in `specs/005-gist-tags/checklists/validation.md`
- [X] T072 Check the finished feature against the constitution, and add the result and anything that was built differently to `specs/005-gist-tags/plan.md`
- [X] T073 Found while running T069: ask in `src/Winnow.Infrastructure/Processing/ProcessingWorker.cs` for all that became due since the worker began to look for work, so that a retry, a waiting reprocessing or an expired lease is not missed (`IItemQueue.GetNextDueAtAsync`), with a test for each in `tests/Winnow.Infrastructure.Tests/Processing/WorkerWakeupTests.cs` that fails before
- [X] T074 Decided by the owner after T043: take a tag also when it is the name of the channel (FR-004), in `src/Winnow.Core/Tags/TagRules.cs` and `src/Winnow.Core/Tags/TagService.cs`, with a test in `tests/Winnow.Web.Tests/Stories/Tags/US1_TagsTests.cs` that fails before. Add gists to `evals/Winnow.Evals/tag-samples.json` whose maker is their subject or is only named, and the mode `--tags makers` in `evals/Winnow.Evals/TagEval.cs`; results into `specs/005-gist-tags/checklists/validation.md`

---

## Dependencies & Execution Order

### Phases

- **Setup** (T001) → **Foundational** (T002–T010) → stories → **Polish** (T063–T074)
- **US1** (T011–T033) needs only the foundation.
- **US2** (T034–T043) needs the tag step of US1 (T025). It changes nothing in the interface.
- **US3** (T044–T062) needs the tag step (T025) and the line (T033) of US1. It does not need US2.

### Inside the phases

- Tests first, and they fail; then core, storage, API, interface.
- T008 needs T006 and T007. T025 needs T009, T023, T024 and T022. T026 needs T025.
- T031 needs T030. T033 needs T031, T032 and T029.
- T041 needs T039 and T040. T043 needs T042, T041 and T038.
- T054 and T055 need T053. T058 needs T054, T055, T056 and T057. T061 needs T060.
- If US2 and US3 are done at the same time, T041 and T057 both change `TagService.cs`, and T040 and T054 both change
  `ItemRepository.cs`: do these one after the other.

### Parallel examples

- **Foundation**: T002, T003, T004 and T005 together; then T009 beside T006.
- **US1**: all tests from T011 to T020 together. Then the server (T022 to T029) beside the interface (T030 to T032).
- **US2**: T034 to T038 together, then T039 beside T040.
- **US3**: T044 to T052 together, then T056 beside T057.
- **Polish**: T063 to T068 together.

---

## Implementation Strategy

**MVP**: Phases 1 to 3. New gists have tags and the new line. It is a whole feature by itself, but its tags do not repeat yet.

**Then** US2 before US3: whoever reprocesses older gists should get tags that already repeat. Otherwise the older gists would have to be reprocessed
once more.

**Where to stop and look**, and what only the owner can do:

| After | The owner |
|---|---|
| T033 | Looks at the pictures of all four layouts, before US2 starts |
| T043 | Sees the figures of a real model and reads the printed tags (SC-005) |
| T062 | Can try everything together |
| T071 | Turns a real phone with a gist open (quickstart §4, row 6), before or after the release |

---

## Where each requirement is built and proven

| Requirement | Built | Proven |
|---|---|---|
| FR-001 to FR-004 | T022, T023, T024, T074 | T011, T012, T043, T074 |
| FR-005 | T022, T024 | T016, T037 |
| FR-006 | T039, T041 | T002, T034, T035, T037, T043 |
| FR-007 | T008, T040 | T035, T036 |
| FR-008 | T025, T026 | T013 |
| FR-009 | T026 | T016 |
| FR-010 | T008, T028 | T003, T016 |
| FR-011 | T032 | T019 |
| FR-012, FR-013 | T030, T031 | T018, T019, T020 |
| FR-014 to FR-016 | T031, T033 | T019, T021 |
| FR-017, FR-018 | T031, T033 | T019, T015, T064 |
| FR-019 | T058, T061 | T051, T052 |
| FR-020 | T058 | T047, T051 |
| FR-021, FR-022 | T054, T058, T060 | T046, T047, T050, T051 |
| FR-022a | T055, T059, T061 | T045, T049, T052 |
| FR-022b | T058 | T048, T004, T070 |
| FR-023 | T029, T060 | T015, T050, T065 |
| FR-024 | T008 | T036 |
| FR-025 | T025, T066 | T017 |
| FR-026 | T031, T061 | T020, T063 |
| FR-027 | T038 | T038, T069 |
| SC-001, SC-002 | T031, T033 | T020 |
| SC-003 to SC-005 | T022, T041 | T043 |
| SC-006 | T054 | T045, T046, T051 |
| SC-007 | T026, T058 | T016, T071 |

| Scenario | Test |
|---|---|
| US1-S1, US1-S6 | T016 |
| US1-S2 to US1-S5 | T019 |
| US2-S1 to US2-S3 | T037 |
| US3-S1 | T052 |
| US3-S2 to US3-S5 | T051, T052 |
| US3-S6 | T051 |

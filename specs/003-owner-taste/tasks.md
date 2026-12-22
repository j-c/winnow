---

description: "Task list for 003-owner-taste"
---

# Tasks: The Owner's Taste

**Input**: Design documents from `/specs/003-owner-taste/`

**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md),
[contracts/](./contracts/), [quickstart.md](./quickstart.md)

**Tests**: REQUIRED (constitution, Principle V). In each phase the test tasks come first and must fail before the implementation starts.
Acceptance tests are named `US{n}_S{m}_{Description}` after the scenario they prove and are in `tests/Winnow.Web.Tests/Stories/Taste/`, because
spec 001 uses the same numbers.

**Organization**: By user story, in priority order: US1, US2, US3 (P1), US4, US5 (P2).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependency on unfinished tasks)
- **[Story]**: The user story the task belongs to (US1–US5)
- Field constraints are cited as `data-model.md Entity.Field` and are not restated

## Path Conventions

From [plan.md](./plan.md#project-structure). Migrations are made for both providers with the `dotnet ef` command in the status section of
[specs/001-youtube-gist/tasks.md](../001-youtube-gist/tasks.md). `openapi.yaml` and `gist-output.schema.json` mean the living contracts in
`specs/001-youtube-gist/contracts/` (research R13).

## Rules for every step

Each phase is merged on its own, and a merge publishes the `latest` image. So each phase brings its own migration, privacy and access tests, and
documentation. One exception, approved by the owner for this spec: the export and the resets come with US4 (plan, "Complexity Tracking").

## Rules for paid runs

Tasks marked **(paid run)** call a real model. Before each one: say how many calls it makes and wait for the owner's go-ahead if it would pass
the spending limit they set. Run at most five calls at once.

---

## Phase 1: Setup

**Purpose**: A known starting point.

- [X] T001 Run `scripts/run-tests.sh` (with `WINNOW_TEST_POSTGRES` and Playwright's Chromium) and `scripts/lint.sh` on the unchanged branch, and fix or record anything that already fails, before any code changes
- [X] T002 Create a database as v0.1.0 leaves it, for the migration tests: a script-free seed in `tests/Winnow.Infrastructure.Tests/Persistence/V010Seed.cs` that migrates to `Initial` only and inserts, with SQL, one finished item for each verdict (the Skim one with two marked key points), one failed and one queued item

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: The gist step writes what watching adds and no verdict; a separate step makes the verdict with the default description and can be
repeated at any time. Every story needs this, and it carries the prompt risk (plan, "Order of work").

**⚠️ CRITICAL**: No user story starts before the evaluation in T040 has passed.

### Tests (write first)

- [X] T003 [P] Tests for additions in a gist: `null`, empty and filled are three different states; sorted, at most 12; can be set once from `null`, and nothing else in a stored gist can change (`data-model.md Gist.Additions`) in `tests/Winnow.Core.Tests/Gists/GistInvariantTests.cs`
- [X] T004 [P] Tests for checking additions: a start is snapped to a caption within the tolerance or the part is dropped; blank and over-long texts and unknown kinds are dropped; a gist with no usable addition is still valid (FR-011) in `tests/Winnow.Core.Tests/Gists/FaithfulnessCheckerTests.cs`
- [X] T005 [P] Tests for the pipeline: the gist answer has additions and no verdict; section summaries carry their additions into the notes in the form of contracts/prompts.md; a partial gist's additions cover only what the gist covers; the rules for the verdict are gone from the prompt (research R1, R6) in `tests/Winnow.Core.Tests/Gists/GistPipelineTests.cs`
- [X] T006 [P] Tests for time shares: each part lasts until the next one starts; uncovered ranges do not count; rounded to 5%; nothing for an unknown length (research R2) in `tests/Winnow.Core.Tests/Gists/TimeSharesTests.cs`
- [X] T007 [P] Tests for the verdict prompt without ratings: exactly the user content of contracts/prompts.md; no caption text, title or maker of the judged item; missing parts and an unknown length are stated; the description is inside its tags and cannot add placeholders in `tests/Winnow.Core.Tests/Taste/VerdictPromptTests.cs`
- [X] T008 [P] Tests for the verdict maker: every row of "Checks on the answer" in contracts/prompts.md; a description such as "write in verse" changes nothing about the form; a Skim without a usable mark is asked once more, then fails; provider and model are taken from the call in `tests/Winnow.Core.Tests/Taste/VerdictMakerTests.cs`
- [X] T009 [P] Tests for `Suggestion` (`data-model.md Suggestion.Verdict`, `Suggestion.CloseCall`, `Suggestion.JumpTo`), for which one is current (`data-model.md Suggestion.OfEarlierGist`) and for the suggestion state of an item with every allowed and forbidden transition of the diagram (`data-model.md Item.SuggestionState`) in `tests/Winnow.Core.Tests/Taste/SuggestionTests.cs` and `tests/Winnow.Core.Tests/Items/ItemStateTests.cs`
- [X] T010 [P] Tests for the item processor: gist stored, then verdict, then done; a failed verdict still finishes the item with its whole gist (FR-016); a temporary provider error is tried twice more; an item interrupted after its gist was stored makes no second gist call; the gist step is given no description (FR-013) in `tests/Winnow.Core.Tests/Items/ItemProcessorTests.cs`
- [X] T011 [P] Tests for `AdditionsWriter`: reads the stored gist and captions; long captions are read in sections with an equal share of the 12 places; the answer goes through the same checks; the gist is otherwise untouched (research R7) in `tests/Winnow.Core.Tests/Gists/AdditionsWriterTests.cs`
- [X] T012 [P] Tests for the task fallbacks: `verdict` and `additions` use their own settings or those of `gist`; an unknown task still throws; the default output limit is 4,000 (contracts/configuration.md) in `tests/Winnow.Infrastructure.Tests/Llm/LlmTaskResolverTests.cs` and `tests/Winnow.Web.Tests/Configuration/ConfigurationTests.cs`
- [X] T013 [P] Persistence tests on both databases: round trip of additions (`null` and empty stay different), suggestions and taste texts; the newest suggestion is the current one; deleting an item deletes its suggestions; the migration from the T002 database keeps every verdict, reason and mark, in `tests/Winnow.Infrastructure.Tests/Persistence/PersistenceTests.cs` and `tests/Winnow.Infrastructure.Tests/Persistence/MigrationTests.cs`
- [X] T014 [P] Queue and worker tests: pending suggestions are claimed before new items by exactly one worker; the lease is renewed; after a restart they are still pending; deleting the item stops the work, in `tests/Winnow.Infrastructure.Tests/Processing/SuggestionQueueTests.cs`
- [X] T015 [P] API and page tests for the moved verdict: `suggestion`, `suggestionState`, nullable `verdict` and `closeCall` as in contracts/api.md; the page shows "Winnow could not make a suggestion" when there is none; a close call is marked in the gist and in the library, in `tests/Winnow.Web.Tests/Api/DtoMapperTests.cs`, `tests/Winnow.Web.Tests/Api/ItemsApiTests.cs` and `tests/Winnow.Web.Tests/Components/DisplayTests.cs`
- [X] T016 [P] Acceptance tests for the scenarios of US3 that need no ratings: `US3_S2` (suggest again), `US3_S5` (a failed verdict and "Try again"), `US3_S7` (close call), `US3_S8` (marks), and `US2_S4` for a redo of an older gist (its list is written and stored first); also: a failed redo keeps the old suggestion and says so, and a redo leaves every stored field of the gist unchanged (SC-002), in `tests/Winnow.Web.Tests/Stories/Taste/US3_SuggestAgainTests.cs`
- [X] T017 [P] Event stream tests: the stream of a gist page stays open while a suggestion is pending, sends the new one and then finishes, in `tests/Winnow.Web.Tests/Events/EventsStreamTests.cs`
- [X] T018 [P] Browser test at 360 px: "Suggest again" updates the page by itself, in `tests/Winnow.E2E.Tests/Taste_US3_RedoTests.cs`
- [X] T019 [P] Tests that the new page route and API operation need a session and the antiforgery token (FR-034), and that nothing of a suggestion's text is logged, in `tests/Winnow.Web.Tests/Auth/AuthModeTests.cs` and `tests/Winnow.Web.Tests/Stories/Taste/PrivacyTests.cs`

### Implementation

- [X] T020 Add `Addition` and `AdditionKind` in `src/Winnow.Core/Gists/Addition.cs`; add additions to `src/Winnow.Core/Gists/Gist.cs` and `src/Winnow.Core/Gists/GistOutput.cs` (`data-model.md Gist.Additions`) and take the verdict, its reason and the key point marks out of both and of `src/Winnow.Core/Gists/KeyPoint.cs` (`data-model.md Gist.Verdict`, `Gist.VerdictReason`, `KeyPoint.WorthJumpingTo`)
- [X] T021 Extend `src/Winnow.Core/Gists/FaithfulnessChecker.cs`: check additions as key points are, and drop the rules about jump marks (T004)
- [X] T022 Change the prompts and schemas as in contracts/prompts.md: `src/Winnow.Core/Gists/Prompts/gist.system.txt`, `section-summary.system.txt`, `section-summary.schema.json` and `specs/001-youtube-gist/contracts/gist-output.schema.json`; adapt `src/Winnow.Core/Gists/GistPipeline.cs`, including the notes of sections and the removal of the jump nudge
- [X] T023 [P] Implement `TimeShares` in `src/Winnow.Core/Gists/TimeShares.cs`
- [X] T024 [P] Implement `Suggestion` and `JumpMark` in `src/Winnow.Core/Taste/Suggestion.cs` (`data-model.md Suggestion.Id`, `Suggestion.ItemId`, `Suggestion.OfEarlierGist`, `Suggestion.Verdict`, `Suggestion.Reason`, `Suggestion.CloseCall`, `Suggestion.JumpTo`, `Suggestion.WithAdditions`, `Suggestion.TasteHash`, `Suggestion.RatingIds`, `Suggestion.Provider`, `Suggestion.Model`, `Suggestion.CreatedAt`) and `TasteText` with its hash in `src/Winnow.Core/Taste/TasteText.cs` (`data-model.md TasteText.Hash`, `TasteText.Text`, `TasteText.IsOwners`, `TasteText.CreatedAt`)
- [X] T025 Embed `specs/003-owner-taste/contracts/verdict-output.schema.json` and add `src/Winnow.Core/Gists/Prompts/verdict.system.txt` and `taste-default.txt` with the texts of contracts/prompts.md, plus the line for the gist language, in `src/Winnow.Core/Winnow.Core.csproj` and `src/Winnow.Core/Gists/PromptTemplates.cs`
- [X] T026 Implement `VerdictPrompt` in `src/Winnow.Core/Taste/VerdictPrompt.cs` and `VerdictMaker` in `src/Winnow.Core/Taste/VerdictMaker.cs` (T007, T008)
- [X] T027 Add the suggestion state to `src/Winnow.Core/Items/Item.cs` (`data-model.md Item.SuggestionState`) and `ITasteRepository` in `src/Winnow.Core/Abstractions/ITasteRepository.cs` with storing and reading suggestions (one item, and many for a library page) and taste texts
- [X] T028 [P] Implement `AdditionsWriter` in `src/Winnow.Core/Gists/AdditionsWriter.cs` with `src/Winnow.Core/Gists/Prompts/additions.system.txt` and the embedded `specs/003-owner-taste/contracts/additions-output.schema.json` (T011)
- [X] T029 Implement `SuggestionService` in `src/Winnow.Core/Taste/SuggestionService.cs` (gist and description in, stored suggestion out; a missing list is written first) and use it in `src/Winnow.Core/Items/ItemProcessor.cs`, with the repeated tries and the restart after a stored gist (T010)
- [X] T030 Map the changes in `src/Winnow.Infrastructure/Persistence/WinnowDbContext.cs`, implement `src/Winnow.Infrastructure/Persistence/TasteRepository.cs`, and make the migration `SeparateVerdicts` for both providers with the data steps of data-model.md, "Migrations" (T013)
- [X] T031 Claim, renew and recover pending suggestions in `src/Winnow.Core/Abstractions/IItemQueue.cs`, `src/Winnow.Infrastructure/Persistence/ItemQueue.cs` and `src/Winnow.Infrastructure/Processing/ProcessingWorker.cs` (T014)
- [X] T032 Add the fallbacks in `src/Winnow.Infrastructure/Llm/LlmTaskResolver.cs` and the new default of `MaxOutputTokens` in `src/Winnow.Infrastructure/Configuration/LlmOptions.cs`; register the new services in `src/Winnow.Infrastructure/InfrastructureServiceCollectionExtensions.cs`
- [X] T033 Update the test support: an in-memory `ITasteRepository`, seeds that have a gist, additions and a suggestion, and default answers for the `verdict` task, in `tests/Winnow.TestSupport/InMemoryTasteRepository.cs`, `tests/Winnow.TestSupport/SeedExtensions.cs` and `tests/Winnow.TestSupport/FakeLlmClient.cs`
- [X] T034 Read the suggestion where the verdict was read from the gist: `src/Winnow.Web/Rendering/ItemViewLoader.cs`, `src/Winnow.Web/Rendering/LibraryPageLoader.cs` (one query for a page, not one for each row), `src/Winnow.Web/Components/ItemView.cs`, `GistView.razor` and `ItemRow.razor`, with "Close call" and the page without a suggestion (T015)
- [X] T035 Add "Suggest again" and, after a failure, "Try again": `src/Winnow.Web/Pages/Items/Suggestion.cshtml` and `Suggestion.cshtml.cs`, with the states of contracts/ui-routes.md in `src/Winnow.Web/Components/GistView.razor` (T016)
- [X] T036 Keep the stream open while a suggestion is pending in `src/Winnow.Web/Events/EventsEndpoint.cs` and `src/Winnow.Web/Pages/Items/Details.cshtml` (T017)
- [X] T037 Change the API: `src/Winnow.Web/Api/Contracts/Dtos.cs`, `src/Winnow.Web/Api/DtoMapper.cs`, `src/Winnow.Web/Api/ItemsEndpoints.cs`, and `openapi.yaml` in the same commit, for `suggestion`, `suggestionState`, `closeCall`, the nullable `verdict` and `POST /items/{id}/suggestion` of contracts/api.md
- [X] T038 [P] Document this step: the tasks `verdict` and `additions` and the new `MaxOutputTokens` in `docs/configuration.md`; the backup and `MaxOutputTokens` for an upgrade from v0.1.0, and choosing a model for the verdict, in `docs/deployment.md`; which parts spec 003 replaces in `specs/001-youtube-gist/spec.md`, `data-model.md` and `contracts/ui-routes.md`
- [X] T039 Extend the evaluation program: judge with the default description, `--repeat N`, a check that additions start at a caption, the share of close calls, and the weighted tokens against the baseline of quickstart.md 2, in `evals/Winnow.Evals/Program.cs` and `evals/Winnow.Evals/EvalChecks.cs`
- [X] T040 **(paid run)** Run the seven samples with an expected verdict five times with `evals/Winnow.Evals`. Needed: at least 28 of 35 as expected (SC-003), entertainment marked as a close call in at most 1 of 5 runs (SC-008), all starts valid and, after reading the gists, no substance that only repeats a key point (SC-010) and no reason that says something neither the gist nor the list says (FR-015). Record the results in `specs/003-owner-taste/checklists/validation.md`. If it fails, change the prompts first and update contracts/prompts.md

**Checkpoint**: Winnow works as before for the owner, with the verdict made separately, and "Suggest again" on every gist. Can be merged.

---

## Phase 3: User Story 1 - Say what the verdict should have been (Priority: P1) 🎯 MVP

**Goal**: Agree with one tap or correct with two, with optional reasons. Opening the video marks it as watched. The rating is kept, also when the
gist is deleted.

**Independent Test**: Correct a verdict with a ready-made reason and one in own words; the gist and the library show it as the owner's, the
suggestion can still be read, and the rating is there after a restart.

### Tests for User Story 1 (write first)

- [X] T041 [P] [US1] Tests for `Rating`: one for each item; changing only a reason does not move the date; reasons without duplicates; blank words become nothing (`data-model.md Rating.Verdict`, `Rating.Reasons`, `Rating.Words`, `Rating.RatedAt`) in `tests/Winnow.Core.Tests/Taste/RatingTests.cs`
- [X] T042 [P] [US1] Tests for `RatingService`: only finished items; an item without a suggestion can be rated; the rating points at the suggestion that was shown, not at a newer one; a suggestion of another item is refused (`data-model.md Rating.SuggestionId`) in `tests/Winnow.Core.Tests/Taste/RatingServiceTests.cs`
- [X] T043 [P] [US1] Tests for deleting and submitting again: keep and forget; a removed item keeps exactly what FR-008 lists; an unrated item is deleted as before; a new submission adopts the rating and the watched mark when it is done, and leaves the kept ones alone when it fails or is deleted; when the new verdict failed, the item has no suggestion, and the earlier one is not shown as current (`data-model.md Suggestion.OfEarlierGist`), in `tests/Winnow.Core.Tests/Items/DeleteServiceTests.cs` and `tests/Winnow.Core.Tests/Items/SubmissionServiceTests.cs`
- [X] T044 [P] [US1] Persistence tests on both databases: round trip and uniqueness of ratings; a removed item is found by none of the existing repository and queue methods; the same video can be removed once and in the library once; adopting is one transaction; the migration `Ratings` keeps all existing data (`data-model.md Item.RemovedAt`, `Rating.ItemId`) in `tests/Winnow.Infrastructure.Tests/Persistence/RatingPersistenceTests.cs`
- [X] T045 [P] [US1] Acceptance tests `US1_S1` to `US1_S9`, with and without htmx, a gist without a suggestion, a rating given while a new suggestion is being made, and that opening a video, deleting or ignoring a gist never makes a rating (FR-007), in `tests/Winnow.Web.Tests/Stories/Taste/US1_RateTests.cs`
- [X] T046 [P] [US1] Tests for the watched mark (`data-model.md Item.WatchedAt`): set by opening and by hand, before and after rating; removed by hand and set again by opening again; opening an item that is not rated stores only the mark, in `tests/Winnow.Web.Tests/Stories/Taste/US1_WatchedTests.cs`
- [X] T047 [P] [US1] API tests: `PUT` and `DELETE /items/{id}/rating`, `PUT` and `DELETE /items/{id}/watched`, `ownersVerdict` in lists, `forgetRating` on delete, 400 and 409 cases of contracts/api.md, in `tests/Winnow.Web.Tests/Api/RatingApiTests.cs`
- [X] T048 [P] [US1] Browser tests at 360 px: agree in one tap and correct in at most two without leaving the gist, one more for each reason (SC-001); opening the video from the title, a key point or the transcript follows the plain link and sets the mark; text typed into the reason field survives an update of the page, touch targets, no sideways scrolling, in `tests/Winnow.E2E.Tests/Taste_US1_RateTests.cs`
- [X] T049 [P] [US1] Extend the session, antiforgery and log tests to the new routes: no reason, title or maker in the log at any level (FR-028, FR-034), in `tests/Winnow.Web.Tests/Auth/AuthModeTests.cs` and `tests/Winnow.Web.Tests/Stories/Taste/PrivacyTests.cs`

### Implementation for User Story 1

- [X] T050 [P] [US1] Implement `Rating` in `src/Winnow.Core/Taste/Rating.cs` (`data-model.md Rating.Id`, `Rating.ItemId`, `Rating.Verdict`, `Rating.Reasons`, `Rating.Words`, `Rating.SuggestionId`, `Rating.RatedAt`)
- [X] T051 [US1] Add removal and the watched mark to `src/Winnow.Core/Items/Item.cs` (`data-model.md Item.RemovedAt`, `Item.WatchedAt`), with the content kind as a constant, and the methods for ratings, removed items and adopting to `src/Winnow.Core/Abstractions/ITasteRepository.cs`
- [X] T052 [US1] Map `Rating`, the query filter and the unique index (`data-model.md Item.VideoId`) in `src/Winnow.Infrastructure/Persistence/WinnowDbContext.cs`, extend `src/Winnow.Infrastructure/Persistence/TasteRepository.cs`, and make the migration `Ratings` for both providers
- [X] T053 [US1] Implement `RatingService` in `src/Winnow.Core/Taste/RatingService.cs` (T042)
- [X] T054 [US1] Keep or forget a rating in `src/Winnow.Core/Items/DeleteService.cs`, and adopt a kept one, with its suggestion marked (`data-model.md Suggestion.OfEarlierGist`), when a new item is done in `src/Winnow.Core/Items/ItemProcessor.cs` (T043)
- [X] T055 [US1] Add `RatingView.razor` in `src/Winnow.Web/Components/`, right after the reason in `GistView.razor`, with the wording of contracts/ui-routes.md, keeping typed text while a fragment is replaced, and "You: …" in `ItemRow.razor`; load ratings in `src/Winnow.Web/Rendering/ItemViewLoader.cs`; styles in `src/Winnow.Web/wwwroot/css/site.css`
- [X] T056 [US1] Add the pages `src/Winnow.Web/Pages/Items/Rating.cshtml` and `Rating.cshtml.cs` (set, change, remove; fragment for htmx, redirect otherwise), and what is kept with "Forget my rating as well" in `src/Winnow.Web/Pages/Items/Delete.cshtml` and `Delete.cshtml.cs`
- [X] T057 [US1] Notice that a video was opened: `src/Winnow.Web/wwwroot/js/opened.js`, loaded in `src/Winnow.Web/Pages/Shared/_Layout.cshtml`; the links to the video marked in `ItemFragment.razor`, `GistView.razor` and `TranscriptView.razor` in `src/Winnow.Web/Components/`; and `src/Winnow.Web/Pages/Items/Watched.cshtml` and `Watched.cshtml.cs` (research R15, T046)
- [X] T058 [US1] Add the rating and watched operations and fields to `src/Winnow.Web/Api/ItemsEndpoints.cs`, `Contracts/Dtos.cs`, `DtoMapper.cs`, the problem codes in `src/Winnow.Web/Api/Problems.cs`, and `openapi.yaml`
- [X] T059 [P] [US1] Document rating, the watched mark, what is kept when a rated gist is deleted, and that the export comes with a later step, in `README.md` and `docs/deployment.md`

**Checkpoint**: Ratings can be collected, seen, corrected and removed one by one. They do not change verdicts yet, and there is no export yet.
Can be merged.

---

## Phase 4: User Story 2 - See what watching would add (Priority: P1)

**Goal**: The gist shows the parts it does not carry, with times, as substance or filler.

**Independent Test**: A padded and a dense video: both list what watching adds, the times open the video at the right place, and the padded one's
parts are mostly filler.

### Tests for User Story 2 (write first)

- [X] T060 [P] [US2] Acceptance tests `US2_S1` to `US2_S5` (for `US2_S4`, that an older gist has no list and does not claim that watching adds nothing, and shows one after a redo; for a check see T093), in `tests/Winnow.Web.Tests/Stories/Taste/US2_WhatWatchingAddsTests.cs`
- [X] T061 [P] [US2] API tests for `additions`: `null`, empty and filled, links, and marks from the suggestion, in `tests/Winnow.Web.Tests/Api/DtoMapperTests.cs`
- [X] T062 [P] [US2] Browser test at 360 px: the list is readable without sideways scrolling, opening one of its times sets the watched mark once US1 is there, and filler is named in words and not only by colour, in `tests/Winnow.E2E.Tests/Taste_US2_AdditionsTests.cs`

### Implementation for User Story 2

- [X] T063 [US2] Add `AdditionsView.razor` in `src/Winnow.Web/Components/`, after the key points in `GistView.razor`, with the three states and the marks of contracts/ui-routes.md, and its links marked like the other links to the video (research R15); styles in `src/Winnow.Web/wwwroot/css/site.css`
- [X] T064 [US2] Add `additions` to `src/Winnow.Web/Api/Contracts/Dtos.cs`, `src/Winnow.Web/Api/DtoMapper.cs` and `openapi.yaml`

**Checkpoint**: US1 and US2 are useful on their own. Can be merged.

---

## Phase 5: User Story 3 - Verdicts that follow my taste (Priority: P1)

**Goal**: Verdicts use the owner's description and ratings, and show what they were based on. (Suggesting again is in the foundation.)

**Independent Test**: Change the description to one that calls for the opposite and redo a verdict: verdict and reason change, and every other
field of the gist stays the same.

### Tests for User Story 3 (write first)

- [ ] T065 [P] [US3] Tests for `RatingSelector`: all up to the limit; beyond it same maker, then same kind and similar length, then newest; never the item's own; unknown maker and length; same input, same choice (FR-019, FR-020; data-model.md, "Values that are computed") in `tests/Winnow.Core.Tests/Taste/RatingSelectorTests.cs`
- [ ] T066 [P] [US3] Tests for rating lines: the form of contracts/prompts.md; never over 190 characters, whatever the owner wrote; no share of filler without additions; the rule that newer and watched ratings count for more is there only with ratings, in `tests/Winnow.Core.Tests/Taste/VerdictPromptTests.cs`
- [ ] T067 [P] [US3] Tests for the description: default without a row; saving, resetting; hash of the default it was edited from; texts that were used are kept once (`data-model.md TasteDescription.Text`, `TasteDescription.EditedFromDefaultHash`, `TasteText.Hash`) in `tests/Winnow.Core.Tests/Taste/TasteDescriptionTests.cs`, and that the migration `TasteDescription` keeps all existing data in `tests/Winnow.Infrastructure.Tests/Persistence/MigrationTests.cs`
- [ ] T068 [P] [US3] Acceptance tests `US3_S1`, `US3_S3`, `US3_S4` and `US3_S6`; also: the gist step gets the same input whatever the description and the ratings are (FR-013), in `tests/Winnow.Web.Tests/Stories/Taste/US3_FollowMyTasteTests.cs`
- [ ] T069 [P] [US3] Extend the privacy tests: the description is never logged (FR-028); description and ratings go only into the input of the `verdict` task (FR-029), in `tests/Winnow.Web.Tests/Stories/Taste/PrivacyTests.cs`

### Implementation for User Story 3

- [ ] T070 [P] [US3] Implement `RatingSelector` in `src/Winnow.Core/Taste/RatingSelector.cs`, with `Winnow:RatingLimit` in `src/Winnow.Infrastructure/Configuration/WinnowOptions.cs` (contracts/configuration.md)
- [ ] T071 [P] [US3] Add the rating lines and their rule to `src/Winnow.Core/Taste/VerdictPrompt.cs` (T066)
- [ ] T072 [US3] Implement `TasteDescription` in `src/Winnow.Core/Taste/TasteDescription.cs` (`data-model.md TasteDescription.Id`, `TasteDescription.Text`, `TasteDescription.EditedFromDefaultHash`, `TasteDescription.UpdatedAt`) and `TasteDescriptionService` beside it; map it and make the migration `TasteDescription` for both providers in `src/Winnow.Infrastructure/Persistence/`
- [ ] T073 [US3] Use the owner's description and the selected ratings in `src/Winnow.Core/Taste/SuggestionService.cs`, and record what was used (`data-model.md Suggestion.TasteHash`, `Suggestion.RatingIds`)
- [ ] T074 [US3] Add "What this suggestion was based on" in `src/Winnow.Web/Components/GistView.razor`, and `tasteChangedSince`, `ratingsConsidered` and `ratingsRemovedSince` in `src/Winnow.Web/Api/Contracts/Dtos.cs`, `src/Winnow.Web/Api/DtoMapper.cs` and `openapi.yaml`
- [ ] T075 [P] [US3] Document `Winnow:RatingLimit` and what is sent to the model provider for a verdict (FR-029) in `docs/configuration.md` and `docs/deployment.md`
- [ ] T076 [US3] Add the taste mode to the evaluation program: `--taste` judges the invented owners of `evals/Winnow.Evals/taste-samples.json` without ratings, with 10 and with 30, and reports agreement and the weighted tokens with 30 ratings, in `evals/Winnow.Evals/Program.cs` and `evals/Winnow.Evals/Winnow.Evals.csproj`
- [ ] T077 [US3] **(paid run)** Run `evals/Winnow.Evals` with `--taste --repeat 3`, and the samples again. Needed: SC-004 for at least two owners, and SC-003 still met. The tokens with 30 ratings (SC-011) are reported and do not stop the work. Record the results in `specs/003-owner-taste/checklists/validation.md`

**Checkpoint**: The purpose of the feature is reached: verdicts follow the ratings. The description can only be edited after US4. Can be merged.

---

## Phase 6: User Story 4 - Read, correct, export and reset my taste (Priority: P2)

**Goal**: One page with everything Winnow knows about the owner's taste.

**Independent Test**: Edit the description, export, reset both parts: the file has everything there was, and Winnow is back to its default with no
ratings.

### Tests for User Story 4 (write first)

- [ ] T078 [P] [US4] Acceptance tests `US4_S1` to `US4_S6`; also: an emptied description is not saved and the reset is offered, and of two saves the last one counts, in `tests/Winnow.Web.Tests/Stories/Taste/US4_TastePageTests.cs`
- [ ] T079 [P] [US4] Tests for the export: the shape of contracts/taste-export.md; every rating with everything FR-004, FR-005 and FR-008 keep; captions only for deleted gists; written one rating at a time, in `tests/Winnow.Core.Tests/Taste/TasteExportTests.cs`
- [ ] T080 [P] [US4] API tests for the description, the ratings, their pages and the export, with the 400 cases of contracts/api.md, in `tests/Winnow.Web.Tests/Api/TasteApiTests.cs`
- [ ] T081 [P] [US4] Persistence test on both databases: after both resets there is no owner's text, rating or removed item left in any table (SC-009; `data-model.md TasteText.IsOwners`) in `tests/Winnow.Infrastructure.Tests/Persistence/TasteResetTests.cs`
- [ ] T082 [P] [US4] Browser test at 360 px for the taste page, a rating of a deleted gist, and the confirmations, in `tests/Winnow.E2E.Tests/Taste_US4_TastePageTests.cs`
- [ ] T083 [P] [US4] Extend the session, antiforgery and log tests to the taste page, its operations and the export (FR-028, FR-034), in `tests/Winnow.Web.Tests/Auth/AuthModeTests.cs` and `tests/Winnow.Web.Tests/Stories/Taste/PrivacyTests.cs`

### Implementation for User Story 4

- [ ] T084 [US4] Add listing (newest first, in pages, deleted gists included), removing one and removing all to `src/Winnow.Core/Taste/RatingService.cs` and `src/Winnow.Infrastructure/Persistence/TasteRepository.cs`, and deleting the owner's texts on a reset to `src/Winnow.Core/Taste/TasteDescriptionService.cs`
- [ ] T085 [US4] Implement `TasteExport` in `src/Winnow.Core/Taste/TasteExport.cs` (T079)
- [ ] T086 [US4] Add the pages `Index`, `Ratings`, `Rating`, `ResetDescription`, `ClearRatings` and `Export` in `src/Winnow.Web/Pages/Taste/` (contracts/ui-routes.md), using `RatingView.razor` for corrections, and the link "Taste" in `src/Winnow.Web/Pages/Shared/_Layout.cshtml`; styles in `src/Winnow.Web/wwwroot/css/site.css`
- [ ] T087 [US4] Add the description, ratings and export operations in `src/Winnow.Web/Api/TasteEndpoints.cs`, with the shapes in `Contracts/Dtos.cs`, the mapping in `src/Winnow.Web/Program.cs`, and `openapi.yaml`
- [ ] T088 [P] [US4] Document the taste page, the export (and that captions can make it large) and the resets in `README.md` and `docs/deployment.md`

**Checkpoint**: The owner controls everything that was learned, and Principle VI is met without an exception. Can be merged.

---

## Phase 7: User Story 5 - See whether it helps (Priority: P2)

**Goal**: A check that shows how often the default taste and the owner's agree with the ratings.

**Independent Test**: With rated gists, a check shows both counts and the items that differ, and leaves gists, verdicts and ratings as they were,
apart from missing lists that were written.

### Tests for User Story 5 (write first)

- [ ] T089 [P] [US5] Tests for the counts: total, for each verdict, watched on their own, wrong Skips that were close calls, items that differ, failed items in neither count, too few under 10 (FR-032) in `tests/Winnow.Core.Tests/Taste/TasteCheckTests.cs`
- [ ] T090 [P] [US5] Tests for the runner: two calls for each rating and one more for a missing list; the item's own rating is never given; one call at a time; stopping; one check at a time; `Running` at startup becomes `Interrupted`; lists that were written stay; a temporary error is tried again, then the item has failed, in `tests/Winnow.Infrastructure.Tests/Processing/TasteCheckRunnerTests.cs`
- [ ] T091 [P] [US5] Persistence tests on both databases: a result goes away with its rating, removing all ratings deletes the checks, only the latest finished check is kept, calls are linked to their check, and the migration `TasteChecks` keeps all existing data (`data-model.md LlmCallRecord.CheckId`) in `tests/Winnow.Infrastructure.Tests/Persistence/TasteCheckPersistenceTests.cs`
- [ ] T092 [P] [US5] API tests: plan (with every part of long captions counted, FR-031), start, progress, stop, result, and the two 409 cases, in `tests/Winnow.Web.Tests/Api/TasteApiTests.cs`
- [ ] T093 [P] [US5] Acceptance tests `US5_S1` to `US5_S7`, with a video submitted during a check (`US5_S2`) and an older gist among the rated ones (`US2_S4`), in `tests/Winnow.Web.Tests/Stories/Taste/US5_CheckTests.cs`
- [ ] T094 [P] [US5] Browser test at 360 px for starting, following and reading a check, in `tests/Winnow.E2E.Tests/Taste_US5_CheckTests.cs`
- [ ] T095 [P] [US5] Extend the session, antiforgery and log tests to the check (FR-028, FR-034), in `tests/Winnow.Web.Tests/Auth/AuthModeTests.cs` and `tests/Winnow.Web.Tests/Stories/Taste/PrivacyTests.cs`

### Implementation for User Story 5

- [ ] T096 [US5] Implement `TasteCheck` and `CheckResult` with the counts in `src/Winnow.Core/Taste/TasteCheck.cs` (`data-model.md TasteCheck.Id`, `TasteCheck.State`, `TasteCheck.Total`, `TasteCheck.Done`, `TasteCheck.Provider`, `TasteCheck.Model`, `TasteCheck.TasteHash`, `TasteCheck.InputTokens`, `TasteCheck.OutputTokens`, `TasteCheck.StartedAt`, `TasteCheck.EndedAt`, `CheckResult.CheckId`, `CheckResult.RatingId`, `CheckResult.OwnersVerdict`, `CheckResult.Watched`, `CheckResult.DefaultVerdict`, `CheckResult.CurrentVerdict`, `CheckResult.DefaultCloseCall`, `CheckResult.CurrentCloseCall`)
- [ ] T097 [US5] Link model calls to a check in `src/Winnow.Core/Llm/ILlmClient.cs`, `src/Winnow.Core/Llm/LlmCallRecord.cs` (`data-model.md LlmCallRecord.CheckId`, `LlmCallRecord.Task`) and the adapters in `src/Winnow.Infrastructure/Llm/`; map everything and make the migration `TasteChecks` for both providers in `src/Winnow.Infrastructure/Persistence/`
- [ ] T098 [US5] Judge without storing in `src/Winnow.Core/Taste/SuggestionService.cs`, count the model calls in `src/Winnow.Core/Taste/TasteCheck.cs`, and implement `src/Winnow.Infrastructure/Processing/TasteCheckRunner.cs` as a hosted service, registered in `src/Winnow.Infrastructure/InfrastructureServiceCollectionExtensions.cs` (T090)
- [ ] T099 [US5] Add the page `Check` in `src/Winnow.Web/Pages/Taste/` with plan, progress over the event stream in `src/Winnow.Web/Events/EventsEndpoint.cs`, stop, result, and tokens in the folded details, and its entry on the taste page
- [ ] T100 [US5] Add the check operations to `src/Winnow.Web/Api/TasteEndpoints.cs`, `Contracts/Dtos.cs`, the codes `check_running` and `nothing_rated` to `src/Winnow.Web/Api/Problems.cs`, and `openapi.yaml`
- [ ] T101 [P] [US5] Document the check in `README.md` and `docs/deployment.md`

**Checkpoint**: All stories work.

---

## Phase 8: Polish & Cross-Cutting Concerns

- [ ] T102 [P] Update `docs/backlog.md`: this idea has a spec, and the points for the redesign from contracts/ui-routes.md, among them the 3 seconds of a player (FR-005a)
- [ ] T103 Run `scripts/run-tests.sh`, `scripts/lint.sh` and `scripts/container-smoke-test.sh`; every line that is not covered is tested or justified in plan.md, "Complexity Tracking"
- [ ] T104 **(paid run)** Go through quickstart.md 3 with a real model on a copy of a v0.1.0 database, including the times of SC-006 and SC-007, and record it in `specs/003-owner-taste/checklists/validation.md`
- [ ] T105 Do the Constitution Check for the finished feature again and remove the exception to Principle VI from `specs/003-owner-taste/plan.md`. The last pull request is merged only when it passes without exceptions
- [ ] T106 Ask the owner to run a check in their own copy once there are 20 ratings (SC-005), and record in `specs/003-owner-taste/checklists/validation.md` only whether it was met (FR-036)

---

## Dependencies & Execution Order

```text
Setup ─▶ Foundational ─▶ T040 passed ─┬─▶ US1 ─┬─▶ US3 ─▶ US4 ─▶ US5 ─▶ Polish
                                      └─▶ US2 ─┘
```

- **US1** and **US2** depend only on the foundation and not on each other. Both change `GistView.razor` and `site.css`.
- **US3** needs the ratings of US1. It does not need US2.
- **US4** needs US1 (ratings) and US3 (the stored description).
- **US5** needs US1 and US3. Its entry is on the page of US4; without US4 the check works through its own page and the API.
- **T106** needs real use and does not hold up a merge.

Within a phase: tests first, then the core, persistence, web and API. `openapi.yaml` changes in the same commit as the endpoint, because the
contract test compares the two.

### Requirements and the tasks that carry them

| Requirement | Tasks |
|---|---|
| FR-001 to FR-004 | T041, T042, T045, T050, T053, T055 to T058 |
| FR-005 | T046, T048, T051, T057, T066, T071 |
| FR-005a | T102 (for the spec that adds a player) |
| FR-006, FR-007 | T045, T046, T055 |
| FR-008, FR-009 | T043, T044, T051, T054, T056 |
| FR-010, FR-011 | T003 to T005, T011, T020 to T022, T028 |
| FR-012 | T060, T063 |
| FR-013, FR-014 | T007, T010, T026, T068 |
| FR-015, FR-015a | T008, T015, T016, T024, T034, T040 |
| FR-016, FR-017 | T010, T011, T014, T016 to T018, T028 to T031, T035, T036 |
| FR-018 to FR-020 | T065, T066, T068, T070, T071, T073 |
| FR-021 | T068, T073, T074 |
| FR-022 | T012, T032 |
| FR-023 to FR-025 | T007, T008, T067, T072, T078, T086 |
| FR-026, FR-027 | T078, T079, T084 to T087 |
| FR-028, FR-029 | T019, T049, T069, T075, T083, T095 |
| FR-030 to FR-033 | T089 to T093, T096 to T099 |
| FR-034 | T037, T047, T058, T064, T087, T100, and the access tests of each phase |
| FR-035 | T048, T062, T018, T082, T094 |
| FR-036 | T076, T106 |

### Parallel opportunities

- **Foundational**: T003 to T019 together; then T023, T024 and T028 beside the main line.
- **US1**: T041 to T049 together. **US2**: T060 to T062 together, and the whole story beside US1.
- **US3**: T065 to T069 together; then T070 and T071. **US4**: T078 to T083 together.
- **US5**: T089 to T095 together. The documentation task of each phase can run beside its implementation.

Tasks of one phase that add to the same test file (for example `PrivacyTests.cs`) are in one task for that reason.

### Parallel example: User Story 1

```text
Task: "Tests for Rating in tests/Winnow.Core.Tests/Taste/RatingTests.cs"
Task: "Tests for RatingService in tests/Winnow.Core.Tests/Taste/RatingServiceTests.cs"
Task: "Persistence tests in tests/Winnow.Infrastructure.Tests/Persistence/RatingPersistenceTests.cs"
Task: "API tests in tests/Winnow.Web.Tests/Api/RatingApiTests.cs"
```

---

## Implementation Strategy

**MVP: Foundation and US1.** The verdict is made separately, and the owner can start rating. Verdicts do not follow the ratings yet, but every
rating given from then on counts later.

**Then one pull request for each step**: foundation, US1, US2, US3, US4, US5, polish. A merge publishes the `latest` image
([docs/releasing.md](../../docs/releasing.md)), so each step is complete in itself, apart from the approved exception. The last pull request has
to meet the constitution without it (T105).

**Stop and look** after T040: if the new prompts do not reach the numbers of the planning tests in the real pipeline, nothing else should be
built on them.

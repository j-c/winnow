---

description: "Task list for 004-interface-rearchitecture"
---

# Tasks: Interface Rearchitecture

**Input**: Design documents from `/specs/004-interface-rearchitecture/`

**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md),
[contracts/](./contracts/), [quickstart.md](./quickstart.md)

**Tests**: REQUIRED (constitution, Principle V; spec SC-012). In each phase the test tasks come first and must fail before the implementation
starts. Acceptance tests are named `US{n}_S{m}_{Description}` after the scenario they prove. They are in `tests/Winnow.E2E.Tests/Interface/` and
`tests/Winnow.Web.Tests/Stories/Interface/`, because specs 001 and 003 use the same numbers.

**Organization**: By user story, in priority order: US1 to US4 (P1), US5 and US6 (P2), US7 (P3).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependency on unfinished tasks)
- **[Story]**: The user story the task belongs to (US1–US7)
- Field rules are cited as `data-model.md Entity.field` and are not restated

## Path Conventions

From [plan.md](./plan.md#project-structure). `openapi.yaml` means the living contract in `specs/001-youtube-gist/contracts/` and changes in the same
commit as the endpoint, because a test compares the two. "ui.md" and "api.md" are the files in [contracts/](./contracts/).

## Rules for every task

- Everything stays on one branch and is merged once, after the last task: every merge to `main` is published (research R17), and FR-001 allows
  no release with half an interface. The pull request is opened after T033 at the earliest, because the checks have no Node before.
- Up to T023 the old pages work and all of today's tests pass. From T025 on, the stories bring the features back one by one.
- Words, order and states come from ui.md. A component shows nothing for a feature that Winnow does not have (FR-003).
- Data from the API is only shown as text. No `v-html`, no browser storage, no address of another server (T003 checks this).
- Browser tests run in all engines of `WINNOW_BROWSERS` (all three when it is not set), wait for a state and never for a time, and use invented gists.
  Firefox has no phone emulation, so there only the sizes of screen and window are set.
- The clock of the test app stands still, so no heartbeat comes unless a test advances it. The page then opens its stream again after two and a half
  heartbeats. A test that needs this sets `Winnow:EventHeartbeatSeconds` to 1.

---

## Phase 1: Setup

**Purpose**: A known starting point, and an empty Vue app that builds everywhere.

- [X] T001 Run `scripts/run-tests.sh` (with `WINNOW_TEST_POSTGRES` and Playwright's Chromium) and `scripts/lint.sh` on the unchanged code, and fix or record anything that already fails
- [X] T002 Create the Vue project with the packages of research R2 and R3 and the settings of R4: `ui/package.json` (scripts `dev`, `build`, `types`, `check`, `format`, `test`), `ui/package-lock.json`, `ui/.npmrc`, `ui/tsconfig.json`, `ui/vite.config.ts` (one script file, for now into `ui/dist`; in development it passes `/api` and the sign-in addresses to the app; `build.license` writes `licenses.txt`), `ui/index.html` with the sentence for browsers without JavaScript and no inline script or style, `ui/src/main.ts` and `ui/src/App.vue`. `types` writes `ui/src/api/schema.d.ts` from `openapi.yaml`. Add `node_modules`, `ui/dist` and the generated types to `.gitignore` and `.dockerignore`
- [X] T003 [P] Tests for the rules of the source folder: every package in `ui/package-lock.json` comes from the npm registry with a checksum; `ui/.npmrc` and `.github/dependabot.yml` have the settings of research R4 and no group with a wildcard; nothing in `ui/src` uses `v-html`, `innerHTML`, `localStorage`, `sessionStorage`, `indexedDB` or an address of another server, in `tests/Winnow.Core.Tests/InterfaceSourceTests.cs`
- [X] T004 [P] Add `.github/dependabot.yml`: npm in `ui/`, monthly, with the cooldown of research R4 and the reason for having no group
- [X] T005 Add `scripts/build-ui.sh` (checks the npm version, `npm ci`, build) and add types, type check and formatting of `ui/` to `scripts/lint.sh`
- [X] T006 Add the stage `ui` to `Dockerfile` (`node:26-alpine`, `npm ci`, build) and try it with `docker build --target ui .`. It has not been tried before (research, "What was not tried")
- [X] T007 Let the browser tests choose their engine: `tests/Winnow.E2E.Tests/PlaywrightHost.cs`, with the engines of `WINNOW_BROWSERS` in `tests/Winnow.E2E.Tests/Browsers.cs` and named screens in `tests/Winnow.E2E.Tests/Screens.cs` (phone of 360 × 740 upright and on its side, large phone, tablet upright and on its side, laptop, 3440 × 1440; light and dark). Today's tests go on in Chromium only. Install the other two engines

**Checkpoint**: The empty app builds locally and in Docker. Winnow is unchanged.

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: The API gives everything that a page needs, the old rules are tested without the old pages, and the new frame replaces them.

**⚠️ CRITICAL**: No user story starts before T033.

### What the API lacks: tests (write first)

- [X] T008 [P] Tests for the session and the rules for `/api`: in all three modes `signedIn` and `csrfToken` as in api.md; 401 without a session; a change is refused without the token and accepted with it, also after signing in again; answers are `no-store`; an unknown address is a 404 problem, and 401 without a session, in `tests/Winnow.Web.Tests/Api/SessionApiTests.cs`
- [X] T009 [P] Tests for live changes: `ready` comes first and nothing that changes after it is missed; each change of status arrives in order as an `ItemSummary`; a new suggestion, `deleted`, and `check` from start to null; `alive` on the clock; no snapshot and no HTML; every open stream gets the changes; headers against buffering; 401 without a session; closing releases the subscription, in `tests/Winnow.Web.Tests/Events/LiveEventsTests.cs` with `tests/Winnow.TestSupport/SseReader.cs`
- [X] T010 [P] Tests that rating, correcting and removing a rating and the watched mark announce the item once, and that nothing is announced for a deleted gist, an unknown item or a refused rating, in `tests/Winnow.Core.Tests/Taste/RatingServiceTests.cs`
- [X] T011 [P] Tests for the three new fields, each also for a deleted gist: `ConsideredRating.itemId`, `RatingPage.total`, `Rating.tldr`, in `tests/Winnow.Web.Tests/Api/DtoMapperTests.cs`, `tests/Winnow.Web.Tests/Api/ItemsApiTests.cs` and `tests/Winnow.Web.Tests/Api/TasteApiTests.cs`

### What the API lacks: implementation

- [X] T012 Add the fields (`data-model.md ConsideredRating.itemId`, `data-model.md RatingPage.total`, `data-model.md Rating.tldr`) in `src/Winnow.Web/Api/Contracts/Dtos.cs`, `src/Winnow.Web/Api/DtoMapper.cs`, `src/Winnow.Web/Api/ItemsEndpoints.cs`, `src/Winnow.Web/Api/TasteEndpoints.cs` and `openapi.yaml` (T011)
- [X] T013 Add `GET /api/v1/session` (`data-model.md Session.signedIn`, `data-model.md Session.csrfToken`), `no-store` for all answers under `/api` and the 404 problem for unknown addresses in `src/Winnow.Web/Api/SessionEndpoints.cs`, `src/Winnow.Web/Program.cs` and `openapi.yaml` (T008)
- [X] T014 Add `GET /api/v1/events` beside the old stream in `src/Winnow.Web/Events/LiveEventsEndpoint.cs` and `openapi.yaml`, with the events of api.md (`data-model.md Ready.heartbeatSeconds`, `data-model.md Ready.interfaceVersion`, `data-model.md CheckProgress.running`). It subscribes before it sends `ready`. The version is a checksum of the built page (T009)
- [X] T015 Announce changes of ratings and the watched mark in `src/Winnow.Core/Taste/RatingService.cs`, and remove a single rating through it in `src/Winnow.Web/Api/TasteEndpoints.cs` (T010)

### Today's rules, tested without the old pages

The tests keep their names and what they prove. They read and change through the API. What they check about the look of a page goes to the tasks named
under [Successors of today's tests](#successors-of-todays-tests).

- [X] T016 Let the test helpers sign in with the form and do everything else through the API: `tests/Winnow.TestSupport/WebForms.cs` (token from the session, submitting, waiting) and `tests/Winnow.TestSupport/TasteBrowser.cs`
- [X] T017 [P] Move the stories of spec 001 to the API: `tests/Winnow.Web.Tests/Stories/US1_GetGistTests.cs`, `US2_TrackProcessingTests.cs`, `US3_LibraryTests.cs`, `US4_ApiTests.cs`
- [X] T018 [P] Move the first three stories of spec 003 to the API: `tests/Winnow.Web.Tests/Stories/Taste/US1_RateTests.cs`, `US1_WatchedTests.cs`, `US2_WhatWatchingAddsTests.cs`, `US3_FollowMyTasteTests.cs`, `US3_SuggestAgainTests.cs`
- [X] T019 [P] Move the other stories of spec 003 and the privacy tests to the API: `tests/Winnow.Web.Tests/Stories/Taste/US4_TastePageTests.cs`, `US5_CheckTests.cs`, `PrivacyTests.cs`
- [X] T020 [P] Take the old pages out of the tests for signing in, keeping redirects, cookies and refusals as they are: `tests/Winnow.Web.Tests/Auth/FormsAuthTests.cs`, `OidcAuthTests.cs`, `AuthModeTests.cs` and `tests/Winnow.Web.Tests/Network/ForwardedHeadersTests.cs`

### The new frame: tests (write first)

- [X] T021 [P] Tests for the page and its files: every address of ui.md answers with the app's page; without a session it leads to the sign-in and back, and `/index.html` does not get around that; headers for files, page and policy as in ui.md, sign-in pages included; a missing file is 404; the addresses under "Removed" in api.md and the old scripts and styles are gone; the sentence for browsers without JavaScript is there, in `tests/Winnow.Web.Tests/ShellTests.cs`
- [X] T022 [P] Browser tests for the frame: on every screen of T007 the page has the layout of FR-010, 767, 768, 1279, 1280, 2399 and 2400 px and phones on their side included; an unknown address says so; no request goes to a server other than Winnow and `ytimg.com`, and the policy reports nothing, in `tests/Winnow.E2E.Tests/Interface/FrameTests.cs`
- [X] T023 [P] Tests without a browser in `ui/tests/`: `client.test.ts` (problems, one retry with a new token, signed out), `live.test.ts` (`ready` reads again, start over after an error and after silence, closed while hidden), `library.test.ts` (the rules under "Library" in data-model.md; an old answer does not undo a newer event), `layout.test.ts` (limits, phones), `format.test.ts` (times, languages, status, verdicts, reasons, caption notes)

### The new frame: implementation

- [X] T024 Serve the app's page for all addresses that are not a file, a sign-in page, the health check or part of the API (`/api`, `/openapi/v1.json`), behind the session check, with cache rules and the policy of research R12 and R14, in `src/Winnow.Web/Shell.cs`, wired in `src/Winnow.Web/Program.cs` (T021). Give `tests/Winnow.TestSupport/WinnowAppFactory.cs` a web folder with a stand-in page, so that only browser tests need the built interface; without it they are skipped with the command that builds it. This task and T025 belong together: neither passes the tests alone
- [X] T025 **The switch.** First check that every row under "Successors of today's tests" names a test or task. Then build into `src/Winnow.Web/wwwroot/` (`ui/vite.config.ts`, `.gitignore`), and delete `src/Winnow.Web/Pages/Index.*`, `Pages/Items/`, `Pages/Taste/`, `Components/`, `Rendering/FragmentRenderer.cs`, `Rendering/LibraryPageLoader.cs`, `Api/ItemFragmentEndpoints.cs`, `Events/EventsEndpoint.cs`, the route `/taste/export`, everything tracked in `wwwroot/`, the htmx answers in `src/Winnow.Web/Auth/AuthenticationSetup.cs`, and the old browser and component tests. Move the loaders that the API uses to `src/Winnow.Web/Api/`. Reduce `src/Winnow.Web/Pages/Shared/_Layout.cshtml` to what the sign-in pages need
- [X] T026 Copy the built interface into the .NET stage of `Dockerfile`, and check in `scripts/container-smoke-test.sh` that the image serves the page, its script and its styles, and has `licenses.txt` with the licences of the packages in the page
- [X] T027 [P] Write the colours and the base styles: `ui/public/css/tokens.css`, `docs/design/interface-redesign/tokens.css` and `tokens.json` with the two colours of research R15, and `ui/public/css/base.css` (type, focus ring, buttons, fields, notes, targets of 44 px, reduced motion), which the sign-in pages share. A test in `tests/Winnow.Core.Tests/InterfaceSourceTests.cs` checks that both files have the same colours
- [X] T028 [P] Implement `ui/src/text/format.ts` and `ui/src/layout/layout.ts` (`data-model.md Layout.name`; research R8). The layout is an attribute on the page that all styles follow
- [X] T029 Implement `ui/src/api/client.ts` (research R7 and R13) and the queries for each kind of data in `ui/src/api/queries.ts`, with the settings of research R7: no request waits for the browser to be online, and nothing is sent again by itself after a failed save
- [X] T030 Implement `ui/src/api/live.ts` (`data-model.md Connection.state`; research R5 and R6) and `ui/src/api/library.ts`, the only place that changes list and gist together
- [X] T031 [P] Build the shared parts in `ui/src/parts/`: `Ask.vue` for all questions (research R10: closed before it is removed), `Fold.vue`, `Loading.vue`, `Failed.vue` with "Try again", `SaveButton.vue`
- [X] T032 Build the frame: `ui/src/routes.ts` with the addresses of ui.md, `ui/src/App.vue` with bar and columns in the order of ui.md, `ui/src/layout/Columns.vue`, `ui/src/layout/TopBar.vue` and `ui/src/NoSuchPage.vue`. The place for the video stays outside the routed pages (plan, "Room for the player")
- [X] T033 Run everything in the checks: `scripts/run-tests.sh` builds the interface, runs Vitest and all browser tests in three engines, and can run only the browser tests or only the others; `scripts/ci/test_report.py` with `scripts/ci/tests/test_test_report.py` for reports of one part and of each engine; `.github/workflows/checks.yml` with Node and one job for each engine; `tests/Winnow.Core.Tests/WorkflowTests.cs`; `specs/002-ci-container-images/contracts/workflows.md`

**Checkpoint**: The empty app opens in every layout and engine, locally and from the image. No old page is left. All rules of specs 001 and 003 are
still tested.

---

## Phase 3: User Story 1 - Read and judge a gist on my phone (Priority: P1) 🎯 MVP

**Goal**: Everything about a gist on a phone: submit, follow, read, judge, open the video, delete.

**Independent Test**: On a screen 360 px wide, submit a video, follow it until its gist is there, rate it, open a key point on YouTube, and
delete it again, without reloading a page or scrolling sideways.

### Tests for User Story 1 (write first)

- [X] T034 [P] [US1] Tests without a browser: the rating that is sent is the last saved one plus the change, one after another for each gist, and never has unsaved words in it; the states of a draft with all changes of the table in data-model.md, in `ui/tests/rating.test.ts` and `ui/tests/drafts.test.ts`
- [X] T035 [P] [US1] Browser tests for submitting and following: `US1_S1`, `US1_S7`, `US1_S8`, three links in a row, a temporary failure, a failure before the title is known, each change of status on the screen within 2 seconds (SC-006), and a known video opened within 2 seconds (SC-005), in `tests/Winnow.E2E.Tests/Interface/US1_FollowTests.cs`
- [X] T036 [P] [US1] Browser tests for reading: `US1_S2`, the verdict named as a suggestion, `US1_S4`, `US1_S10`, the notes on missing parts, automatic captions and language, what the suggestion was based on (with a deleted gist, without ratings, and from before spec 003), a long word, a picture of another shape that moves nothing, a gist that does not exist, and the transcript of a gist that was finished while its page was open, in `tests/Winnow.E2E.Tests/Interface/US1_ReadTests.cs`
- [X] T037 [P] [US1] Browser tests for judging: `US1_S3` with tap, middle button and keyboard, `US1_S5`, `US1_S6`, one tap to agree and one to correct (SC-005), a gist without a suggestion, a close call, a new suggestion that fails, in `tests/Winnow.E2E.Tests/Interface/US1_RateTests.cs`
- [X] T038 [P] [US1] Browser tests for the library: `US1_S9` for a rated and an unrated gist, older items following while scrolling, each once, the owner's verdict before the suggestion, and the empty library, in `tests/Winnow.E2E.Tests/Interface/US1_LibraryTests.cs`

### Implementation for User Story 1

- [X] T039 [US1] Implement `ui/src/state/drafts.ts` (`data-model.md Draft.reason`, `data-model.md Draft.description`, `data-model.md Draft.correction`) and `ui/src/state/rating.ts` (T034)
- [X] T040 [US1] Build the library in `ui/src/library/`: `AddLink.vue`, `LibraryList.vue` (pages of 50, more while scrolling, own correction when an item comes in on top), `LibraryRow.vue` with status, failure, retry and delete, `NothingYet.vue` for the empty library
- [X] T041 [US1] Build the frame of a gist in `ui/src/gist/`: `GistPage.vue` with the states of ui.md (not finished, failed, gone, not found, cannot be loaded), `GistHead.vue`, and `VideoLink.vue`, which every link to the video uses and which sets the watched mark
- [X] T042 [P] [US1] Build `ui/src/gist/Moments.vue` for key points and what watching adds (FR-018), and `ui/src/gist/Notes.vue`
- [X] T043 [US1] Build `ui/src/gist/Suggestion.vue` with its states and "Suggest again", and `ui/src/gist/Rating.vue` with `ui/src/parts/DraftField.vue`: each tap is saved at once, words only with Save (FR-025, FR-025a)
- [X] T044 [P] [US1] Build `ui/src/gist/Basis.vue`. A suggestion with `withAdditions: false` is one from before spec 003 and has its own sentence
- [X] T045 [P] [US1] Build `ui/src/gist/Transcript.vue`: drawn in portions after the gist (research R11), lines with the anchors of ui.md, opened by a key point's link
- [X] T046 [US1] Build `ui/src/gist/DeleteGist.vue` with the question of ui.md, used by the gist and the rows

**Checkpoint**: Winnow is usable on a phone, apart from the Taste page.

---

## Phase 4: User Story 2 - Go from gist to gist on a large screen (Priority: P1)

**Goal**: The list stays beside the gist on large screens, as a strip on tablets, with more columns at 21:9.

**Independent Test**: With a library of more than one page, open the same gist at 800, 1440 and 3440 px, choose other gists from the list, and
confirm the columns of FR-010, that the list keeps its place, and that no tab was opened.

### Tests for User Story 2 (write first)

- [X] T047 [P] [US2] Browser tests for the list beside the gist: `US2_S1`, `US2_S4` to `US2_S8`, the empty library and its first video, and that list and gist agree after each change (FR-026), in `tests/Winnow.E2E.Tests/Interface/US2_ListBesideGistTests.cs`
- [X] T048 [P] [US2] Browser tests for the columns: `US2_S2`, `US2_S3`, `US2_S9`, each column scrolling by itself, the width of the gist's lines at 1440 and 3440 px, the shape of the video's place before, during and after its picture loads, in `tests/Winnow.E2E.Tests/Interface/US2_ColumnsTests.cs`
- [X] T049 [P] [US2] Browser test for SC-003: ten gists in a row in a library of 500, one of them with a transcript of 5,000 lines, each readable within 1 second, no tab opened, the list not moved, in `tests/Winnow.E2E.Tests/Interface/US2_SpeedTests.cs`

### Implementation for User Story 2

- [X] T050 [US2] Put the library list into the list column with the open gist marked (FR-009, FR-011, FR-012), in `ui/src/library/ListColumn.vue`
- [X] T051 [US2] Put the link field into the bar from 768 px on, on the library and on gists, in `ui/src/layout/TopBar.vue`. A new video goes to the top of the list and the open gist stays; a known one opens
- [X] T052 [P] [US2] Build the invitation for a large screen without a chosen gist (FR-013a), also after deleting the open one, and in its place the words for an empty library, in `ui/src/library/StartPlace.vue`
- [X] T053 [US2] Build the strip of the tablet layout and the full list as a dialog over the page, in `ui/src/library/Strip.vue` with `ui/src/parts/Ask.vue`'s way of opening and closing
- [X] T054 [P] [US2] Build the video's place (FR-013) in `ui/src/gist/VideoPlace.vue`: 16:9 from the start, the picture no wider than it is
- [X] T055 [US2] Place the transcript in the right column and at 21:9 in its own, always open, in `ui/src/layout/Columns.vue` and `ui/src/gist/Transcript.vue`. A key point's link marks the line there and does not move the gist (FR-021)

**Checkpoint**: All four layouts work for library and gist.

---

## Phase 5: User Story 3 - Nothing I am doing gets lost (Priority: P1)

**Goal**: Typed words, the place on the page and the current state survive updates, turning, going back, and lost connections.

**Independent Test**: Type into the reason field, and before saving have a new suggestion arrive, tap a ready-made reason, and change the width of
the window across two layouts. Confirm that the words are still there and not saved, then save them and confirm that they are.

### Tests for User Story 3 (write first)

- [X] T056 [P] [US3] Tests without a browser: which changes of address ask and which do not (`ui/tests/leaving.test.ts`), and which block is remembered and when it is put back (`ui/tests/place.test.ts`)
- [X] T057 [P] [US3] Browser tests for words (SC-004): `US3_S1`, `US3_S2`, `US3_S3` for another gist, Back, another page, a known link and reloading, `US3_S8`; no request and no browser storage has the words before Save; deleting the gist asks only once, in `tests/Winnow.E2E.Tests/Interface/US3_WordsTests.cs`
- [X] T058 [P] [US3] Browser tests for places: `US3_S4` through all layouts with an open question, an unfolded part and typed words, `US3_S6`, `US3_S7`, Back and Forward through library, gists and pages (FR-028), a new item that moves neither the list nor the library, in `tests/Winnow.E2E.Tests/Interface/US3_PlaceTests.cs`
- [X] T059 [P] [US3] Browser tests for the connection: `US3_S5` and `US3_S9`; a gist, a new item and a suggestion finished while the page was hidden or not connected (SC-006); answers of 502; a server that goes silent; late answers to submitting and to retry; two gists chosen quickly; a gist deleted elsewhere, also while words are typed; a second window that does not overwrite newer words; a new version of the interface, in `tests/Winnow.E2E.Tests/Interface/US3_ConnectionTests.cs`

### Implementation for User Story 3

- [X] T060 [US3] Ask before leaving in `ui/src/state/leaving.ts` with the router and `ui/src/App.vue`, and with the browser's own question for closing and reloading (`data-model.md`, "Leaving")
- [X] T061 [US3] Implement `ui/src/layout/place.ts` (research R9) and use it in `ui/src/gist/GistPage.vue`, `ui/src/library/LibraryList.vue` and the other pages. Nothing else may set a scroll position
- [X] T062 [US3] Show what was not saved or not loaded, with another try, wherever something is saved or loaded, and "No connection. Trying again…" in `ui/src/layout/TopBar.vue` (FR-027)
- [X] T063 [US3] Handle the end of a session in `ui/src/api/client.ts` and `ui/src/layout/SignedOutNotice.vue`: to the sign-in when nothing is unsaved, otherwise the message, and on with a new token afterwards (FR-031)
- [X] T064 [US3] Load the page again at the next change of address when `interfaceVersion` has changed and nothing is unsaved, in `ui/src/api/live.ts` and `ui/src/routes.ts`

**Checkpoint**: SC-004 and SC-006 are met in all engines.

---

## Phase 6: User Story 4 - Get in, however my copy is protected (Priority: P1)

**Goal**: The three modes work as before, with sign-in pages in the new design.

**Independent Test**: Start Winnow in each of the three modes, open the address of a gist, and confirm that I get there directly, after the
form, or after the provider, and that without signing in nothing of the library can be seen.

### Tests for User Story 4 (write first)

- [X] T065 [P] [US4] Tests for the sign-in page without a browser: the sixth attempt gets the page with status 429 and how long to wait; the limit is as today; signing out leads to "Signed out" in both modes; status codes and texts of the two error pages; no form without its token, in `tests/Winnow.Web.Tests/Auth/FormsAuthTests.cs` and `tests/Winnow.Web.Tests/Auth/OidcAuthTests.cs`
- [X] T066 [P] [US4] Browser tests in all three modes, with `tests/Winnow.TestSupport/FakeOidcProvider.cs`: `US4_S1` to `US4_S6`, Back after signing out, and signing out with unsaved words, in `tests/Winnow.E2E.Tests/Interface/US4_GetInTests.cs`

### Implementation for User Story 4

- [X] T067 [US4] Draw the sign-in pages in the new design: `src/Winnow.Web/Pages/Shared/_Layout.cshtml`, `src/Winnow.Web/Pages/Account/*.cshtml` and `ui/public/css/sign-in.css`
- [X] T068 [US4] Move the limit of attempts into `src/Winnow.Web/Pages/Account/Login.cshtml.cs` with `src/Winnow.Web/Auth/LoginRateLimiting.cs`, and take the middleware out of `src/Winnow.Web/Program.cs`
- [X] T069 [US4] Sign out from `ui/src/layout/TopBar.vue` as in research R13, only where there is a session, and lead to `/signed-out` from `src/Winnow.Web/Pages/Account/Logout.cshtml.cs` in both modes

**Checkpoint**: All P1 stories work.

---

## Phase 7: User Story 5 - See and correct my taste (Priority: P2)

**Goal**: Description, ratings, export, both resets and the check, in the new design.

**Independent Test**: On a phone and on a large screen, change the description, correct the rating of a deleted gist, export, run a check, stop
another one, and reset both parts, and confirm that each has the same effect as in version 0.2.1.

### Tests for User Story 5 (write first)

- [X] T070 [P] [US5] Browser tests on a phone and a laptop: `US5_S1` to `US5_S5` and `US5_S7`; removing one rating asks first; unsaved text on both pages is asked about; the export of an ended session leads to the sign-in, in `tests/Winnow.E2E.Tests/Interface/US5_TasteTests.cs`
- [X] T071 [P] [US5] Browser tests for `US5_S6`: plan, start, progress, leaving and coming back, stop, start again; the result with too few ratings, wrong Skips, failures, differences and details; nothing rated; a check that was interrupted, in `tests/Winnow.E2E.Tests/Interface/US5_CheckTests.cs`

### Implementation for User Story 5

- [X] T072 [US5] Build `ui/src/taste/TastePage.vue` and `ui/src/taste/DescriptionForm.vue` with the texts of today's page, the note on a changed default and the question before going back to the default (`data-model.md Draft.description`)
- [X] T073 [US5] Build `ui/src/taste/RatingsList.vue` with older ratings following, the export, and the question before forgetting all, which names their number
- [X] T074 [P] [US5] Build `ui/src/taste/RatingPage.vue`: the TL;DR, what had been suggested, one Save for the whole correction (`data-model.md Draft.correction`), and removing after a question
- [X] T075 [P] [US5] Build `ui/src/taste/CheckPage.vue`, following the check over the live stream

**Checkpoint**: Everything that 0.2.1 shows or does is there again.

---

## Phase 8: User Story 6 - Use it with the keyboard or a screen reader (Priority: P2)

**Goal**: Every function works with the keyboard alone, and a screen reader is told where one is and what changed.

**Independent Test**: With the keyboard only, submit a video, open its gist from the list, rate it with a reason, and delete it, and confirm at
each step that the names, headings, states and messages that a screen reader is given are right.

### Tests for User Story 6 (write first)

- [X] T076 [P] [US6] Browser tests with the keyboard only: the independent test above, `US6_S1`, `US6_S3` for every question and the strip, in `tests/Winnow.E2E.Tests/Interface/US6_KeyboardTests.cs`
- [X] T077 [P] [US6] Browser tests for what a screen reader and a changed display get: `US6_S2`, `US6_S4`, `US6_S5`, `US6_S6` at 320 px on every page, `US6_S7`, in `tests/Winnow.E2E.Tests/Interface/US6_ScreenReaderTests.cs`
- [X] T078 [P] [US6] Browser test that runs `axe-core` from `ui/node_modules` for WCAG 2.2 A and AA on every page and every state of ui.md, sign-in pages and questions included, on a phone and a laptop, light and dark (SC-008), in `tests/Winnow.E2E.Tests/Interface/US6_AccessibilityTests.cs`

### Implementation for User Story 6

- [X] T079 [US6] Implement titles, focus on the heading after a change of page, and polite and immediate messages in `ui/src/layout/announce.ts`, and use them in `ui/src/routes.ts`, `ui/src/gist/GistPage.vue` and `ui/src/library/LibraryList.vue` as under "Keyboard and screen readers" in ui.md
- [X] T080 [US6] Add the link past the list in `ui/src/App.vue`, and bring order, names, pressed states and focus of all parts in line with T076 and T077
- [X] T081 [US6] Fix what T078 finds in `ui/src/` and `ui/public/css/`. A rule is never switched off; if one is wrong for a case, plan.md says why

**Checkpoint**: SC-008 is met.

---

## Phase 9: User Story 7 - Do the same through the HTTP API (Priority: P3)

**Goal**: Whatever the interface shows or does, a script can see and do.

**Independent Test**: With the API alone, go through the list of FR-002 and confirm that each entry can be done, and that everything a gist shows
is in the answer.

### Tests for User Story 7 (write first)

- [X] T082 [P] [US7] Acceptance tests `US7_S1` to `US7_S4`, with one step for each row of FR-002 (SC-010) and every operation without a session (SC-011), in `tests/Winnow.Web.Tests/Stories/Interface/US7_ApiTests.cs`
- [X] T083 [P] [US7] Browser test that goes through the interface and compares each request with `openapi.yaml`: besides files and the sign-in pages, only documented operations are used (FR-034), in `tests/Winnow.E2E.Tests/Interface/US7_OnlyTheApiTests.cs`

### Implementation for User Story 7

- [X] T084 [US7] Close the gaps that T082 and T083 find, and describe the live events, the session and the token in `openapi.yaml` so that a script can be written from it alone. On a protected copy it uses the session of a browser; signing in with the password is not described for scripts

**Checkpoint**: All stories work.

---

## Phase 10: Polish & Cross-Cutting Concerns

- [X] T085 [P] Browser test for SC-001: every row of FR-002 done once in each of the four layouts, in `tests/Winnow.E2E.Tests/Interface/EverythingInEveryLayoutTests.cs`
- [X] T086 [P] Browser test for SC-002: every page and state at the eight widths and on phones on their side, light and dark: nothing scrolls sideways, every control has 44 × 44 px except links in running text, on a phone's side at least two thirds of the height are left to the gist, and the colours follow the system, in `tests/Winnow.E2E.Tests/Interface/SizesTests.cs`
- [X] T087 [P] Browser test for SC-007 in Chromium: with an empty cache, 10 Mbit/s and 50 ms delay the library can be used within 2 seconds, in `tests/Winnow.E2E.Tests/Interface/FirstOpenTests.cs`
- [X] T088 [P] Test for SC-009 on both databases: a database as 0.2.1 leaves it, made with SQL at its last migration in `tests/Winnow.Infrastructure.Tests/Persistence/V021Seed.cs`, needs no migration and keeps everything, in `tests/Winnow.Infrastructure.Tests/Persistence/MigrationTests.cs`
- [X] T089 [P] Update the documents for users: `README.md` (tests, "How it is built", Node for building, JavaScript needed), `docs/configuration.md`, `docs/deployment.md` with a part "From v0.2.1 to a later version" that has the release notes of the plan, `deploy/examples/traefik/README.md`, `docs/releasing.md` (npm updates and `min-release-age-exclude`)
- [X] T090 [P] Replace the page contracts: `specs/001-youtube-gist/contracts/ui-routes.md` and `specs/003-owner-taste/contracts/ui-routes.md` point to ui.md; update `specs/001-youtube-gist/contracts/configuration.md` and `specs/002-ci-container-images/contracts/image.md`; note in `specs/001-youtube-gist/spec.md` (FR-016b) and `specs/003-owner-taste/spec.md` what spec 004 changed
- [X] T091 [P] Update `docs/backlog.md` (this step is done; what stays for the player and later specs) and `docs/design/interface-redesign/README.md` (the two new colours, what was built differently)
- [X] T092 Go through [FR-002](#fr-002-and-the-tests-that-show-it) and [Successors of today's tests](#successors-of-todays-tests): every row has a test that exists and passes. Then look for leftovers of the old interface in `src/`, `tests/`, `docs/` and `README.md`
- [X] T093 Run `scripts/run-tests.sh`, `scripts/lint.sh`, `scripts/secret-scan.sh` and `scripts/container-smoke-test.sh`. Every line in `src/` that is not covered is tested or justified in plan.md, "Complexity Tracking"
- [X] T094 Go through quickstart.md 3 with the published image of 0.2.1 and the new image on the same volume, with invented gists, and note the result in `specs/004-interface-rearchitecture/checklists/validation.md`
- [X] T095 Do the Constitution Check for the finished feature again in `specs/004-interface-rearchitecture/plan.md`. The pull request is merged only when it passes

---

## Dependencies & Execution Order

```text
Setup ─▶ API (T008–T015) ─▶ rules without pages (T016–T020) ─▶ switch and frame (T021–T033)
                                                                        │
              ┌─────────────────────────────────────────────────────────┘
              └─▶ US1 ─┬─▶ US2 ─▶ US3 ─┬─▶ US6 ─▶ US7 ─▶ Polish
                       ├─▶ US4 ────────┤
                       └─▶ US5 ────────┘
```

- **US1** needs only the foundation. The other stories need its library and gist.
- **US2** needs the list of US1. **US3** needs US2, because words and places have to survive a change of layout.
- **US4** needs the bar. Only its test of signing out with unsaved words needs US3 (T060), and T069 comes after T062, because both
  change `TopBar.vue`.
- **US5** needs the drafts of US1 (T039). Only its tests of unsaved text need US3 (T060).
- **US6** and **US7** go through all pages, so they come last.

Within a phase: tests first, then modules without components, then components.

### Parallel opportunities

- **Setup**: T003 and T004. **API**: T008 to T011 together. **Rules without pages**: T017 to T020 together, after T016.
- **Frame**: T021 to T023 together; then T027, T028 and T031 beside the main line.
- **US1**: T034 to T038 together; then T042, T044 and T045. **US2**: T047 to T049 together; then T052 and T054.
- **US3**: T056 to T059 together. **US4**: T065 and T066; the story beside US2 and US3, except T069.
- **US5**: T070 and T071 together; then T074 and T075; the whole story beside US2 to US4.
- **US6**: T076 to T078 together. **US7**: T082 and T083 together. **Polish**: T085 to T091 together.

### Parallel example: User Story 1

```text
Task: "Tests for rating and drafts in ui/tests/rating.test.ts and ui/tests/drafts.test.ts"
Task: "Browser tests for submitting and following in tests/Winnow.E2E.Tests/Interface/US1_FollowTests.cs"
Task: "Browser tests for reading in tests/Winnow.E2E.Tests/Interface/US1_ReadTests.cs"
Task: "Browser tests for judging in tests/Winnow.E2E.Tests/Interface/US1_RateTests.cs"
Task: "Browser tests for the library in tests/Winnow.E2E.Tests/Interface/US1_LibraryTests.cs"
```

---

## Implementation Strategy

**MVP: Foundation and US1.** After it, Winnow can be used on a phone and tried by the owner from the branch. It is not released: FR-001 wants all
pages at once.

**Then the P1 stories** in the order US2, US3, US4, then US5, US6 and US7, each with its tests passing in all three engines before the next one
starts.

**Stop and look** at three points: after T006, if the interface cannot be built in the image; after T033, when the old pages are gone; and after US3,
because the hardest faults are there. Its tests are repeated ten times in each engine, since the prototype's faults came up only now and then.

---

## Requirements and the tasks that carry them

| Requirement | Tasks |
|---|---|
| FR-001 | T021, T025, T092 |
| FR-002 | T085 and the table below |
| FR-003, FR-004 | T048, T092 |
| FR-005 | T021, T058, T088, T094 |
| FR-006 | T006, T026, T089 |
| FR-007 | T003, T022, T024 |
| FR-008, FR-009 | T027, T050, T077, T086 |
| FR-010 to FR-013a | T022, T028, T032, T047, T048, T050 to T055 |
| FR-014 | T058, T061 |
| FR-015, FR-016 | T032, T040, T051, T069, T072 |
| FR-017 to FR-019 | T036, T037, T041 to T043 |
| FR-020, FR-021 | T037, T041, T045, T048, T055 |
| FR-022 to FR-024 | T009, T014, T030, T057, T059 |
| FR-025 to FR-025b | T034, T037, T039, T043, T057, T060 |
| FR-026 | T010, T015, T023, T030, T047, T059 |
| FR-027, FR-028 | T031, T057, T058, T061, T062 |
| FR-029, FR-030 | T008, T020, T021, T024, T065 to T069 |
| FR-031 | T059, T063 |
| FR-032 | T076 to T081 |
| FR-033, FR-034 | T008 to T015, T082 to T084 |
| FR-035 | T094, and the rules for every task |

### FR-002 and the tests that show it

T085 goes through all rows in all layouts. These tests look closely at each.

| Area | Tests |
|---|---|
| Submitting | T035, T047 |
| Library | T035, T038, T047 |
| Progress | T009, T035, T059 |
| Failure | T035, T047 |
| Gist | T036 |
| What watching adds | T036 |
| Suggestion | T036, T037 |
| Rating | T037, T057 |
| Watched | T037 |
| Transcript | T036, T048 |
| Deleting | T038, T047, T057 |
| Taste | T070 |
| Check | T071 |
| Getting in | T065, T066 |

### Successors of today's tests

Only tests that read or use an old page are listed. "Rule" is what stays under the same name and is checked through the API. "Look" is what a browser
test takes over.

**Browser tests**, all replaced:

| Today | Successor |
|---|---|
| `SC008_every_page_fits_the_screen_has_big_controls_and_follows_the_colour_scheme`, `US1_Mobile_touch_targets_are_at_least_44_pixels` | T086 |
| `The_placeholder_of_a_deleted_video_does_not_push_the_page_down` | T036, T048 |
| `US1_Mobile_paste_a_link_watch_it_progress_and_read_the_gist_without_reloading` | T035 (`US1_S1`), T036 |
| `US1_A_gist_finished_while_the_page_was_not_connected_still_appears` | T059 |
| `US1_The_transcript_appears_when_the_gist_is_finished_right_after_another_update` | T036 |
| `US2_Mobile_three_quick_submissions_show_independent_live_rows_a_failure_reason_and_a_working_retry`, `US2_Mobile_a_temporary_failure_offers_retry_and_retry_works` | T035 |
| `US2_A_late_answer_about_a_new_row_does_not_undo_a_newer_live_update`, `US2_A_late_answer_to_retry_does_not_undo_a_newer_live_update` | T023, T059 |
| `US2_A_video_added_to_the_page_and_finished_while_the_phone_was_disconnected_is_updated_on_reconnect` | T059 |
| `US3_Mobile_scrolling_to_the_end_loads_older_videos_a_page_at_a_time`, `US3_Mobile_delete_asks_first_and_cancel_keeps_the_video` | T038 |
| `US3_Mobile_resubmitting_a_known_link_lands_on_the_existing_gist_within_two_seconds` | T035 |
| `SC001_Agree_with_one_tap_correct_with_one_and_give_reasons_with_one_each_without_leaving_the_gist`, `Opening_the_video_follows_the_plain_link_and_marks_it_as_watched` | T037 |
| `Words_are_saved_and_what_is_being_typed_survives_a_new_suggestion`, `Words_are_saved_also_when_the_gist_was_redrawn_after_the_last_letter` | T057 (`US3_S1`), saved with Save |
| `Words_are_saved_also_when_the_field_is_left_the_moment_the_gist_was_redrawn` | T057: leaving the field no longer saves (FR-025), and the words stay |
| `US2_Mobile_the_list_fits_the_screen_names_filler_in_words_and_opens_the_video` | T036, T037, T086 |
| `US3_Mobile_suggest_again_shows_the_new_suggestion_by_itself`, `Suggest_again_also_works_on_a_page_that_was_open_while_its_gist_was_made` | T037 (`US1_S6`) |
| `US4_Mobile_the_description_is_changed_and_reset_after_a_question`, `US4_Mobile_the_rating_of_a_deleted_gist_is_corrected_and_older_ones_come_while_scrolling`, `US4_Mobile_export_then_forget_all_ratings_after_a_question` | T070 |
| `US5_Mobile_start_follow_and_read_a_check`, `US5_Mobile_a_check_that_the_live_progress_drew_can_be_stopped_and_started_again` | T071 |

**Tests without a browser that go away**:

| Today | Successor |
|---|---|
| `Vendored_assets_are_served_locally`, `The_layout_loads_scripts_from_this_server_only` | T021, T022 |
| `The_stylesheet_has_light_and_dark_tokens_and_touch_targets` | T027, T086 |
| `Every_verdict_is_worded_as_a_suggestion` | T036 |
| `Every_status_has_a_label`, `Times_read_like_a_player`, `Language_codes_become_names_and_unknown_ones_stay_as_they_are`, `The_caption_note_says_when_captions_are_automatic_or_in_another_language` | T023 (`format.test.ts`) |
| `On_connect_the_current_state_of_every_unfinished_item_is_sent`, `An_item_the_page_is_waiting_for_is_in_the_snapshot_even_when_it_has_finished`, `Finished_items_are_not_in_the_snapshot`, `The_stream_of_a_gist_page_stays_open_until_its_new_suggestion_is_there` | T009 (no snapshot), T023 and T059 (the page reads again) |
| `Each_state_change_arrives_in_order_and_ends_with_done`, `Every_open_stream_gets_the_changes`, `A_heartbeat_comment_arrives_every_configured_interval_on_the_clock`, `The_stream_has_the_headers_that_keep_proxies_from_buffering_it`, `Closing_the_stream_releases_the_subscription`, `Event_data_is_a_complete_html_fragment_spread_over_data_lines`, `The_event_stream_requires_a_session` | T009 |
| `US2_S2_The_home_page_streams_compact_rows_for_the_items_in_progress`, `Its_progress_comes_over_the_live_stream_which_closes_at_the_end`, `A_page_that_connects_after_the_end_gets_the_result_at_once` | T009, T035, T071 |
| `None_mode_has_no_sign_out_button`, `A_signed_in_page_offers_sign_out`, `The_layout_carries_the_token_for_htmx` | T008, T066 |
| `An_unauthenticated_htmx_request_gets_401_with_a_redirect_to_login`, `An_htmx_request_without_a_current_url_returns_to_the_requested_path` | T008, T059 (`US3_S9`) |
| `A_post_without_an_antiforgery_token_is_rejected`, `US1_S5_A_post_without_the_antiforgery_token_is_refused`, `Every_unsafe_call_from_a_page_needs_the_antiforgery_token`, `US3_S4_Delete_needs_the_antiforgery_token_and_unknown_items_are_404` | T008, T019, T065 |
| `US1_The_home_page_has_the_submit_box_and_the_status_fragment_resyncs` | T038, T059 |
| `US1_S4_The_transcript_endpoint_serves_it_once_the_item_is_done` | `The_transcript_can_be_fetched_once_it_exists` (exists) |
| `US2_S3_The_htmx_submit_shows_the_error_inline_without_leaving_the_page`, `US2_S3_The_htmx_submit_adds_the_new_row_to_the_top_of_the_list`, `US3_S2_An_htmx_resubmit_is_sent_to_the_existing_item_page`, `US2_S6_Retry_from_htmx_returns_the_fresh_fragment` | T035 |
| `US3_S1_An_empty_library_invites_the_first_link` | T038 |
| `US3_Items_without_a_cursor_goes_home`, `A_page_marker_that_Winnow_did_not_make_is_refused_and_none_leads_to_the_taste_page` | T021 (addresses that are gone); the API refuses such a marker already |
| `Everything_works_without_javascript_as_plain_forms`, `US3_S2_Without_javascript_a_page_asks_first_and_posting_goes_back_to_the_gist` | None: forms no longer have to work without JavaScript (spec, Assumptions). T021 checks the sentence that says so |
| `Every_link_to_the_video_stays_a_plain_link_and_is_noticed` | T037 |
| `The_api_and_the_ui_share_one_library`, `US4_S1_Submit_poll_and_fetch_the_gist_and_it_matches_what_the_ui_shows` | T083; the rest of the second stays as a rule (T017) |

**Tests without a browser that stay as rules**:

| File | Rule | Look |
|---|---|---|
| `Stories/US1_GetGistTests.cs` | T017 | T035, T036 |
| `Stories/US2_TrackProcessingTests.cs` | T017 | T035 |
| `Stories/US3_LibraryTests.cs` | T017 | T035, T038, T058 |
| `Stories/US4_ApiTests.cs` | T017 | none needed |
| `Stories/Taste/US1_RateTests.cs`, `US1_WatchedTests.cs` | T018 | T037, T038 |
| `Stories/Taste/US2_WhatWatchingAddsTests.cs` | T018 | T036 |
| `Stories/Taste/US3_FollowMyTasteTests.cs`, `US3_SuggestAgainTests.cs` | T018 | T036, T037 |
| `Stories/Taste/US4_TastePageTests.cs` | T019 | T070 |
| `Stories/Taste/US5_CheckTests.cs` | T019 | T071 |
| `Stories/Taste/PrivacyTests.cs` | T019 | none needed |
| `Auth/FormsAuthTests.cs`, `OidcAuthTests.cs`, `AuthModeTests.cs`, `Network/ForwardedHeadersTests.cs` | T020, T065 | T066 |
| `Api/TasteApiTests.cs` (the export is the same file as the page's) | T012 | T070 (`US5_S7`) |

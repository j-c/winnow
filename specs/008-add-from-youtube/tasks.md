---

description: "Task list for 008-add-from-youtube"
---

# Tasks: Add a Video Straight From YouTube

**Input**: Design documents from `/specs/008-add-from-youtube/`

**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md),
[contracts/adding.md](./contracts/adding.md), [contracts/browser-button.md](./contracts/browser-button.md), [quickstart.md](./quickstart.md)

**Tests**: REQUIRED (constitution, Principle V). In each phase the test tasks come first and must fail before the implementation starts. Acceptance
tests are named `US{n}_S{m}_{Description}` after the scenario they prove. Browser tests are in `tests/Winnow.E2E.Tests/Adding/`, because earlier specs
use the same numbers.

**Organization**: By user story: US1, US2 and US3 (P1), US4 (P2).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependency on unfinished tasks)
- **[Story]**: The user story the task belongs to (US1–US4)
- Field rules are cited as `data-model.md Entity.field` and are not restated

## Path Conventions

From [plan.md](./plan.md#project-structure). "adding.md" and "browser-button.md" are the two [contracts](./contracts). "The stand-in" is a page that the
tests make themselves and that takes the place of YouTube: a list of links and a page of one video.

## Rules for every task

- Everything stays on the branch `008-add-from-youtube` and is merged once, after the last task.
- The HTTP API, the database and the content security policy do not change, and nothing is added that runs in Winnow or in the button. If a task seems to
  need it, stop and say so.
- `/add` is the only address that adds without the API, and only `src/Winnow.Web/Add/Sender.cs` decides what is own. No page adds anything because of its
  address.
- No default test needs YouTube or the internet. Addresses are invented, and new examples use freely licensed videos (FR-029).
- `ui/extension/winnow.js` uses no functions of the browser's extensions, and no file of the extension has an address of anybody's Winnow.
- Browser tests run in all engines of `WINNOW_BROWSERS`, those with the extension in Chromium only. They wait for a state and never for a time.
- After a change in `ui/`, build it before the browser tests.

---

## Phase 1: Setup

**Purpose**: A known starting point.

- [X] T001 Run `scripts/run-tests.sh` (with `WINNOW_TEST_POSTGRES` and all three engines) and `scripts/lint.sh` on the unchanged code, and record anything that already fails in `specs/008-add-from-youtube/checklists/validation.md`
- [X] T002 [P] Let the owner install a throwaway page on their phone that is described like Winnow, and share a video to it from the YouTube app (quickstart §1, rows 1, 2, 3, 5 and 7). Record in `specs/008-add-from-youtube/checklists/validation.md` whether it installs, what arrives in which field, the value of `Sec-Fetch-Site`, and whether the cookie comes along, without models of devices, names of hosts, or what was shared. If it does not install, stop before Phase 3 and decide with the owner

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: `/add` works with every way of protection, tells own from foreign, and the library shows what came of it.

**⚠️ CRITICAL**: No user story starts before this phase is complete. `/add` is never there without the tests against foreign websites (T009).

### Tests (write first)

- [X] T003 [P] Move the examples of `tests/Winnow.Core.Tests/Items/YouTubeVideoIdTests.cs` into one list for C# and JavaScript, `tests/Fixtures/youtube-links.json`, with whether each is a video link and of which video, and let that test read it. No example goes away
- [X] T004 [P] Tests for data-model.md "Shared text" (FR-008): a link alone; with a title before it and words behind it; in the title field; in `url`; in brackets, in quotes and at the end of a sentence; on a line of its own; two links; a channel, a playlist, a web page, nothing at all; what is passed on has nothing for tracking, in `tests/Winnow.Core.Tests/Items/SharedTextTests.cs`
- [X] T005 [P] Tests for every row of adding.md "Who sent it", with a missing, an unknown and a doubled header and with `Sec-Purpose`, in `tests/Winnow.Web.Tests/Add/SenderTests.cs`
- [X] T006 [P] Tests for every row of adding.md "What happens" with `none`, `forms` and `oidc`: address of the redirect, `no-store`, what is in the library afterwards; a foreign request for a known and for an unknown video gets the same answer (FR-024); more than 16 KB, another kind of form, broken encoding; a text of 2,000 characters; no redirect to anywhere but this Winnow; signed in with one identity that is not allowed, in `tests/Winnow.Web.Tests/Add/AddTests.cs`
- [X] T007 [P] Tests for data-model.md "Noted video": every rule of the cookie with an HTTP and an HTTPS address; own, sign-in, added once; another video; used twice; after 15 minutes; two videos shared while signed out; foreign, sign-in, not added (FR-023); a wrong value, in `tests/Winnow.Web.Tests/Add/NotedVideoTests.cs`
- [X] T008 [P] Tests for what the library reads from its address (adding.md "In the library"): each of the three words, none, two at once, empty, over-long, and other words left alone, in `ui/tests/arrived.test.ts`
- [X] T009 Browser tests with a real foreign page (FR-023, SC-005), which leads to `/add` by link, form, frame, script, a new window and a page loaded ahead, with `none` and with `forms`, signed in and signed out: nothing is added, also not after the sign-in, until "Get gist" is pressed, in `tests/Winnow.E2E.Tests/Adding/ForeignPageTests.cs`, with what the new browser tests share in `tests/Winnow.E2E.Tests/Adding/AddingTest.cs`
- [X] T010 Browser tests for the messages of adding.md "In the library" in each layout: words, the field, the address afterwards, status and alert for a screen reader, the focus on none of the buttons, the message that goes with the next thing the owner does, and a text with markup shown as text, in `tests/Winnow.E2E.Tests/Adding/ArrivingTests.cs`

### Implementation

- [X] T011 [P] Find the video in a shared text in `src/Winnow.Core/Items/SharedText.cs`: `data-model.md Shared text.title`, `data-model.md Shared text.text` and `data-model.md Shared text.url`, each by `YouTubeVideoId` (T004)
- [X] T012 [P] Decide own or foreign, and set, use and delete the noted video (`data-model.md Noted video.Name and value`, `data-model.md Noted video.Used`, `data-model.md Noted video.Rules`), in `src/Winnow.Web/Add/Sender.cs` (T005, T007)
- [X] T013 Add `GET` and `POST /add` in `src/Winnow.Web/Add/AddEndpoint.cs` after adding.md "What happens", adding through `SubmissionService`, reached without a session, and left out of the description of the API; map it in `src/Winnow.Web/Program.cs` (T006)
- [X] T014 [P] Read the three words once in `ui/src/library/arrived.ts` and take them out of the address (T008); add `/add` to what the app answers in `ui/vite.config.ts`
- [X] T015 Show the messages and fill in the field in `ui/src/library/AddLink.vue`, for the field in the library and the one in the bar (T010)

**Checkpoint**: `/add` can be used from any browser, and no foreign website can add anything.

---

## Phase 3: User Story 1 - Send a video from the phone's share menu (Priority: P1) 🎯 MVP

**Goal**: Winnow can be installed on an Android phone, and a video shared to it is in the library.

**Independent Test**: On an Android phone with Winnow installed from the browser, share a video from the YouTube app to Winnow. The video is in the
library without anything having been copied or typed.

### Tests for User Story 1 (write first)

- [X] T016 [P] [US1] Tests for the files of adding.md "Installing": answered without a session in all modes and with the right types; the names of the shared fields are those that `/add` reads; each picture has the size that the description says; the background script handles no event; Winnow's security policy is unchanged (FR-006, FR-011), in `tests/Winnow.Web.Tests/Add/InstallingTests.cs`
- [X] T017 [P] [US1] Browser tests `US1_S1` to `US1_S5`: Chromium's own check for installing finds nothing; a form like that of a phone, sent from Winnow's own origin on a phone's screen, adds the video, opens a known one, and says that there is none; reload, back, forward, a restored page, and a deleted gist (FR-005), in `tests/Winnow.E2E.Tests/Adding/US1_PhoneTests.cs`
- [X] T018 [P] [US1] Browser tests that the background script registers in every engine, answers no request and keeps nothing, that nothing is said where it cannot be registered, and `US1_S6`: with Winnow stopped, the browser's own message, and nothing kept (FR-010), in `tests/Winnow.E2E.Tests/Adding/US1_NothingKeptTests.cs`
- [X] T019 [US1] Allow exactly the new files in `tests/Winnow.E2E.Tests/Interface/US7_OnlyTheApiTests.cs`

### Implementation for User Story 1

- [X] T020 [P] [US1] Draw the three pictures of adding.md "Installing" from `ui/public/favicon.svg`: `ui/public/icon-192.png`, `ui/public/icon-512.png`, `ui/public/icon-maskable-512.png`
- [X] T021 [US1] Add `ui/public/manifest.webmanifest` and its line in `ui/index.html` (T016, T017)
- [X] T022 [US1] Add the empty `ui/public/sw.js` and register it in `ui/src/main.ts` (T018)
- [X] T023 [US1] Run a copy of the branch with invented gists at an address that the phone trusts, and let the owner go through quickstart §1. Write what happened into `specs/008-add-from-youtube/checklists/validation.md`. Correct research.md R2, R4 and R10, and the spec first if the phone behaves in another way

**Checkpoint**: The phone works. This is the first state that is of use.

---

## Phase 4: User Story 2 - Add a video on the computer without leaving YouTube (Priority: P1)

**Goal**: Right-click or the button in the toolbar adds a video, and a small window says what came of it.

**Independent Test**: With the button loaded in Chromium and the address of a Winnow stored, add three videos from a list by right-click. The page is
never left, and all three are in the library.

### Tests for User Story 2 (write first)

- [X] T024 [P] [US2] Tests without a browser for `ui/extension/winnow.js`: every example of `tests/Fixtures/youtube-links.json`, for the rule and for the patterns of the right-click menu; every row of data-model.md "Address of Winnow"; what each answer means, for every row of data-model.md "What became of a try"; no redirect followed, given up after 10 seconds, and no request for something that is no video (FR-014), in `ui/tests/extension.test.ts`
- [X] T025 [P] [US2] Tests for `ui/extension/manifest.json` against browser-button.md "What it asks the browser for": exactly these permissions, no host before it is asked for, no script in pages, nothing that a page can call, version 127, and that each file it names is there (FR-016, SC-007), in `ui/tests/extension-manifest.test.ts`
- [X] T026 [US2] Write the common base of the tests with the extension in `tests/Winnow.E2E.Tests/Adding/ButtonTest.cs`: Chromium with a copy of the extension that already has the permission for the test's Winnow; the stand-in in `tests/Winnow.E2E.Tests/Adding/stand-in.html`; choosing the entry of the menu; reading the small window
- [X] T027 [P] [US2] Browser tests `US2_S1` to `US2_S6`, and three videos one after the other: what is said, "Open", the page that stays as it was, no request to Winnow on a page without a video, in `tests/Winnow.E2E.Tests/Adding/US2_ButtonTests.cs`
- [X] T028 [P] [US2] Browser tests for every other row of browser-button.md "The small window" and for the sign on the icon when it cannot be opened, with words for a screen reader, focus, Escape, and the accessibility check in light and dark (FR-015, FR-027), in `tests/Winnow.E2E.Tests/Adding/SmallWindowTests.cs`

### Implementation for User Story 2

- [X] T029 [US2] Let the tools of `ui/` check, format and test the extension: `ui/tsconfig.json`, `ui/package.json` and `ui/package-lock.json` with `@types/chrome` for development only
- [X] T030 [US2] Write the rules and calls in `ui/extension/winnow.js`: `data-model.md Address of Winnow.Kept` and `data-model.md What became of a try.State`, and what is sent as in browser-button.md "What it sends" (T024)
- [X] T031 [P] [US2] Add `ui/extension/manifest.json` with a public key whose private half is not kept, and `ui/extension/icon-16.png`, `icon-32.png`, `icon-48.png` and `icon-128.png` (T025)
- [X] T032 [US2] Add the menu entry, the adding, and what came of the last try to `ui/extension/background.js` (T027)
- [X] T033 [US2] Build the small window in `ui/extension/popup.html`, `ui/extension/popup.js` and `ui/extension/style.css`, with the words of browser-button.md (T027, T028)

**Checkpoint**: The button works in a browser that has the address.

---

## Phase 5: User Story 3 - It still works when Winnow asks who I am (Priority: P1)

**Goal**: With every way of protection, signed in and signed out, no video has to be shared or chosen twice.

**Independent Test**: With `none`, `forms` and `oidc`, add a video the way the phone does and with the button, once signed in and once signed out.

### Tests for User Story 3 (write first)

- [X] T034 [P] [US3] Browser tests `US3_S1`, `US3_S2`, `US3_S4` and `US3_S5` for the phone's way, with `forms` and with a provider that asks and one that knows the owner already (research R2): added once, after the sign-in; not signed in, nothing added and nothing to be seen, in `tests/Winnow.E2E.Tests/Adding/US3_PhoneTests.cs`
- [X] T035 [P] [US3] Browser tests `US3_S1` and `US3_S3` for the button with `none`, `forms` and `oidc`, and with cookies of other sites blocked: "Sign in" leads through the sign-in to the added video (SC-004); the button keeps nothing but the address (FR-021), in `tests/Winnow.E2E.Tests/Adding/US3_ButtonTests.cs`
- [X] T036 [P] [US3] Browser tests with a login of another program in front of Winnow: the button says so, and does not say that Winnow is broken; a share that arrives empty gets its message, in `tests/Winnow.E2E.Tests/Adding/LoginInFrontTests.cs`
- [X] T037 [P] [US3] Browser tests that a foreign page can learn nothing (FR-024): neither from `/add`, nor from the API, nor from the button, whether a video is there or the owner is signed in, in `tests/Winnow.E2E.Tests/Adding/NothingToLearnTests.cs`

### Implementation for User Story 3

- [X] T038 [US3] Add "Sign in" and "Open Winnow" to `ui/extension/popup.js` and `ui/extension/background.js`, and correct in `src/Winnow.Web/Add/` what T034 to T037 find

**Checkpoint**: Sign-in can be switched on without losing either way.

---

## Phase 6: User Story 4 - Set up the browser button (Priority: P2)

**Goal**: The settings page leads from nothing to the first video, on the computer and on the phone.

**Independent Test**: On a browser that has never seen the button, follow the settings page until a video is added, with nothing else to look up.

### Tests for User Story 4 (write first)

- [X] T039 [P] [US4] Browser tests `US4_S1` to `US4_S4` and `US4_S6`: every row of browser-button.md "The set-up page"; an address that is not kept; the old host's permission given back, but not when it is the same host; the address kept by a copy from another folder; accessibility check in light and dark, in `tests/Winnow.E2E.Tests/Adding/US4_SetUpTests.cs`
- [X] T040 [P] [US4] Tests for `GET /add-to-winnow.zip`: every file of `ui/extension/`, unchanged and at the top; type and name; needs a session with `forms` and `oidc` (FR-018, FR-019), in `tests/Winnow.Web.Tests/Add/ButtonDownloadTests.cs`
- [X] T041 [P] [US4] Browser tests `US4_S5`, `US4_S7` and `US4_S8` (the offer to install is held back on every page and comes only from the button, FR-030; with a made-up `beforeinstallprompt`): "Adding videos" in the settings, in each layout and over HTTP and a secure address, and the downloaded button loaded into Chromium, in `tests/Winnow.E2E.Tests/Adding/US4_SettingsTests.cs`

### Implementation for User Story 4

- [X] T042 [US4] Build the set-up page in `ui/extension/setup.html` and `ui/extension/setup.js`, and lead to it from the small window (T039)
- [X] T043 [US4] Embed `ui/extension/` in `src/Winnow.Web/Winnow.Web.csproj`, copy it for the build in `Dockerfile`, pack it in `src/Winnow.Web/Add/ButtonDownload.cs`, and add the address in `src/Winnow.Web/Program.cs` and `ui/vite.config.ts` (T040)
- [X] T044 [US4] Hold back `beforeinstallprompt` from `ui/src/main.ts` on, and keep it for the button "Install Winnow" (FR-030). Write "Adding videos" in `ui/src/settings/AddingVideos.vue` and put it into `ui/src/settings/SettingsPage.vue`, as in adding.md "In the settings" (T041)
- [X] T045 [US4] Let the owner go through quickstart §3, rows 1 to 8, in Edge and Chrome with the real YouTube, and see on the phone that nothing offers the installation until the button is pressed. Write what happened into `specs/008-add-from-youtube/checklists/validation.md`
- [X] T055 [US4] Let the download bring the address of its Winnow in `ui/extension/home.json`, and let the set-up page suggest it (FR-017, the owner's wish of 2026-12-30): tests first in `tests/Winnow.Web.Tests/Add/ButtonDownloadTests.cs` and `tests/Winnow.E2E.Tests/Adding/US4_SetUpTests.cs`, then `src/Winnow.Web/Add/ButtonDownload.cs` and `ui/extension/setup.js`. "Copy" goes from `ui/src/settings/AddingVideos.vue`, because nothing has to be entered any more

**Checkpoint**: All four stories work.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: The documents, and the checks before a release.

- [X] T046 [P] Add the three messages of the library and "Adding videos" to the walk through everything in `tests/Winnow.E2E.Tests/Interface/EveryStateTest.cs`
- [X] T047 [P] Tests with the keyboard alone for the messages and "Adding videos" (FR-027), in `tests/Winnow.E2E.Tests/Interface/US6_KeyboardTests.cs`
- [X] T048 [P] Describe both ways in `README.md`, and in `docs/deployment.md` what each needs, what Google learns, a proxy with its own login, and shared links in the logs of a proxy (FR-026)
- [X] T049 [P] Say in `docs/releasing.md` when the version of the button goes up, and bring `docs/backlog.md` up to date: sharing from a phone, tokens, a store
- [X] T050 [P] Add notes about what this feature changes to `specs/001-youtube-gist/spec.md` (FR-030), `specs/004-interface-rearchitecture/contracts/ui.md` and `specs/007-marked-points/spec.md` (FR-028)
- [X] T051 [P] Check the files for installing and the download in `scripts/container-smoke-test.sh`
- [X] T052 Run `scripts/run-tests.sh`, `scripts/lint.sh`, `scripts/container-smoke-test.sh` and `scripts/secret-scan.sh`. Nothing is skipped, and the description of the API and the database are unchanged
- [X] T053 Let the owner go through the rest of quickstart §3 with the finished feature. SC-001, SC-002, SC-003 and SC-006 are measured there. Write what happened into `specs/008-add-from-youtube/checklists/validation.md` (released without the measurements, which are named there)
- [X] T054 Check the finished feature against the constitution, and add the result and anything that was built differently to `specs/008-add-from-youtube/plan.md`

---

## Dependencies & Execution Order

### Phases

- **Setup** (T001, T002) → **Foundational** (T003–T015) → stories → **Polish** (T046–T054)
- **US1** (T016–T023) needs the foundation. T002 decides whether it is built as planned.
- **US2** (T024–T033) needs only the list of examples (T003). It can be built beside US1.
- **US3** (T034–T038) needs US1's way in (T021) only for T034, and US2 for T035 and T038.
- **US4** (T039–T045) needs US2.

### Inside the phases

- Tests first, and they fail; then rules, then the server, then pages.
- T010 needs T009, for what they share. T013 needs T011 and T012. T015 needs T014.
- T023 needs T013, T015, T021 and T022.
- T027 and T028 need T026. T032 needs T030 and T031. T033 needs T032.
- T041 needs T040 for the file. T045 needs T042, T043 and T044.
- T053 needs T052. T054 is the last one.
- Changed more than once, so one after the other: `src/Winnow.Web/Program.cs` and `ui/vite.config.ts` (T013, T014, T043), `ui/extension/popup.js` (T033,
  T038, T042), `ui/extension/background.js` (T032, T038).

### Parallel examples

- **Foundation**: T003 to T008 together; then T011, T012 and T014 together.
- **US1**: T016, T017 and T018 together; then T020 beside T021.
- **US2**: T024 and T025 together; T031 beside T030; T027 and T028 together after T026.
- **US3**: T034 to T037 together.
- **US4**: T039, T040 and T041 together.
- **Polish**: T046 to T051 together.

---

## Implementation Strategy

**MVP**: Phases 1 to 3. The phone is where adding a video is the most work today, and where the most is unknown.

**Then** US2 and US3, and US4 last. The button is of use to the owner only with US4, because the address is entered there.

**One release**: everything is merged together, unless the owner wants the phone sooner. Then the merge after T023 needs T034 and T046 to T052 for what is
there.

**Where to stop and look**, and what only the owner can do:

| After | The owner |
|---|---|
| T002 | Tries on their phone whether a page like Winnow can be installed and shared to |
| T023 | Shares videos to the real Winnow on their phone, and decides what happens to unsaved text |
| T045 | Sets up the button in Edge and Chrome, and uses it on YouTube |
| T053 | Goes through the rest of quickstart §3, before the release |

---

## Where each requirement is built and proven

| Requirement | Built | Proven |
|---|---|---|
| FR-001 | T003, T011, T030 | T003, T004, T024 |
| FR-002 | T030, T032 | T024, T027 |
| FR-003 | T013 | T006, T017 |
| FR-004 | T013, T015, T033 | T006, T010, T027, T028 |
| FR-005 | T013 | T017 |
| FR-006 | T020, T021 | T016, T017, T023 |
| FR-007 | T021 | T002, T023 |
| FR-008 | T011 | T004 |
| FR-009 | T013, T015 | T010, T017 |
| FR-010 | T022 | T018, T023 |
| FR-011 | T021, T022 | T016, T018, T052 |
| FR-012 | T031 | T027, T045 |
| FR-013 | T030, T032 | T024, T027 |
| FR-014 | T030, T032 | T024, T027 |
| FR-015 | T033 | T027, T028 |
| FR-016 | T031 | T025 |
| FR-017 | T042, T055 | T039, T055 |
| FR-018 | T031, T043 | T039, T040 |
| FR-019 | T043, T044 | T040, T041 |
| FR-030 | T044 | T041, T045 |
| FR-020 | T013, T038 | T006, T034, T035 |
| FR-021 | T030 | T035 |
| FR-022 | T012, T038 | T007, T034, T035 |
| FR-023 | T012, T013 | T005, T007, T009 |
| FR-024 | T013 | T006, T037 |
| FR-025 | T029, T043 | T040, T052 |
| FR-026 | T048 | T053 |
| FR-027 | T015, T033, T042, T044 | T010, T028, T039, T046, T047 |
| FR-028 | T030 | T024, T027 |
| FR-029 | T003, T026 | T052 |
| SC-001 | T021 | T053 |
| SC-002 | T032 | T053 |
| SC-003 | T022, T033 | T053 |
| SC-004 | T012, T038 | T034, T035 |
| SC-005 | T012, T013 | T009 |
| SC-006 | T044 | T053 |
| SC-007 | T031 | T025, T045 |

| Scenario | Test |
|---|---|
| US1-S1 to US1-S5 | T017 (S1 on a real phone: T023) |
| US1-S6 | T018 |
| US2-S1 to US2-S6 | T027 |
| US3-S1 | T034, T035 |
| US3-S2, US3-S4, US3-S5 | T034 (S5 also T009) |
| US3-S3 | T035 |
| US4-S1 to US4-S4, US4-S6 | T039 |
| US4-S5, US4-S7, US4-S8 | T041 |

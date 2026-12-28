---

description: "Task list for 006-video-player"
---

# Tasks: Playing Videos inside Winnow

**Input**: Design documents from `/specs/006-video-player/`

**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md),
[contracts/](./contracts/), [quickstart.md](./quickstart.md)

**Tests**: REQUIRED (constitution, Principle V). In each phase the test tasks come first and must fail before the implementation starts. Acceptance
tests are named `US{n}_S{m}_{Description}` after the scenario they prove. They are in `tests/Winnow.E2E.Tests/Player/`, because specs 001, 003, 004
and 005 use the same numbers.

**Organization**: By user story: US1 to US3 (P1), US4 to US6 (P2).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependency on unfinished tasks)
- **[Story]**: The user story the task belongs to (US1–US6)
- Field rules are cited as `data-model.md Entity.field` and are not restated

## Path Conventions

From [plan.md](./plan.md#project-structure). `openapi.yaml` means the living contract in `specs/001-youtube-gist/contracts/` and changes in the same
commit as the server, because a test compares the two. "ui.md", "player.md", "api.md" and "configuration.md" are the files in
[contracts/](./contracts/). "The stand-in" is the page that takes the place of YouTube's player in tests (player.md).

## Rules for every task

- Everything stays on one branch and is merged once, after the last task.
- No default test calls YouTube. Only T028, T035 and T074 use the real player, by hand.
- Gists in tests and pictures are invented, and real videos are freely licensed ones (FR-039).
- `ui/src/player/youtube.ts` is the only file that knows YouTube's messages, and `ui/src/layout/place.ts` the only one that sets a scroll position.
- The player's frame is never moved in the document. Only styles say where it stands.
- "Suggest again", "Reprocess" and "Delete" stay as they are (FR-038).
- Browser tests run in all engines of `WINNOW_BROWSERS`, and wait for a state and never for a time. Long waits use the browser's clock of Playwright.
- After a change in `ui/`, build it before the browser tests.

---

## Phase 1: Setup

**Purpose**: A known starting point. The feature needs no new project, package or tool.

- [X] T001 Run `scripts/run-tests.sh` (with `WINNOW_TEST_POSTGRES` and all three engines) and `scripts/lint.sh` on the unchanged code, and record anything that already fails in `specs/006-video-player/checklists/validation.md`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: The server allows the player and tells the number of seconds, the messages are understood, and tests have a stand-in for YouTube.

**⚠️ CRITICAL**: No user story starts before this phase is complete.

### Tests (write first)

- [X] T002 [P] Tests for the setting (configuration.md): 3 by default, 0 and 3600 are taken, −1, 3601 and a word stop the start with the name of the setting (FR-028), in `tests/Winnow.Web.Tests/Configuration/ConfigurationTests.cs`
- [X] T003 [P] Tests that the first live message has `watchedAfterSeconds` with the default and with another value (api.md), in `tests/Winnow.Web.Tests/Events/LiveEventsTests.cs`
- [X] T004 [P] Change the test of the policy: frames only from YouTube's player address (ui.md "Policy"), and still no script, style or connection from anywhere else (FR-032), in `tests/Winnow.Web.Tests/ShellTests.cs`
- [X] T005 [P] Tests without a browser for the messages of player.md: the greeting is repeated until the first answer, then the three subscriptions; each command as it is written there and only to the player's origin; each `event` with its meaning; messages of another window or origin, text that is no JSON, and unknown events change nothing; nothing counts before the player has named the video that was asked for, in `ui/tests/youtube.test.ts`
- [X] T006 [P] Tests without a browser for data-model.md "Phases" and "What counts as playback": every row of the table of phases, and that a player that is paused and silent stays paused; the moment asked for counts after a jump until the player is there, at most 3 seconds, also when an old time still arrives; the time is unknown until the video first plays; loading, pauses, jumps in both directions and a video that stands still while it "plays" do not count; double speed counts as real seconds, in `ui/tests/playback.test.ts`
- [X] T007 [P] Change `The_interface_names_no_other_server`: the origin of YouTube's player may stand in `ui/src/player/youtube.ts` and nowhere else, and the address of YouTube's script nowhere (FR-032), in `tests/Winnow.Core.Tests/InterfaceSourceTests.cs`
- [X] T008 Write the stand-in of player.md as `tests/Winnow.E2E.Tests/Player/stand-in.html` with `tests/Winnow.E2E.Tests/Player/StandIn.cs`, which gives it for every address under `/embed/`, tells it what to do and records loads, addresses and commands. A test asks for it in `tests/Winnow.E2E.Tests/Interface/InterfaceTest.cs`. In every other test, a request to YouTube's player stays a fault, so that all of them notice a player that loads unasked (SC-005). Its own tests compare it with the sequences recorded in player.md, in `tests/Winnow.E2E.Tests/Player/StandInTests.cs`

### Implementation

- [X] T009 Add `data-model.md WinnowOptions.WatchedAfterSeconds` with its check in `src/Winnow.Infrastructure/Configuration/WinnowOptions.cs` (T002)
- [X] T010 Send it in the first live message: `src/Winnow.Web/Api/Contracts/Dtos.cs`, `src/Winnow.Web/Events/LiveEventsEndpoint.cs` and `openapi.yaml`, then make `ui/src/api/schema.d.ts` anew with `npm run types` (T003)
- [X] T011 [P] Allow the player's frame in `src/Winnow.Web/Shell.cs` (T004)
- [X] T012 Keep the number of seconds of the last `ready` message where the player can read it, null until it is known, in `ui/src/api/live.ts` and `ui/src/api/queries.ts`, with a test in `ui/tests/live.test.ts`; add the field to the message that `tests/Winnow.E2E.Tests/Interface/US3_ConnectionTests.cs` writes itself
- [X] T013 [P] Implement the frame and its messages in `ui/src/player/youtube.ts` (T005, T007)
- [X] T014 [P] Implement phase, time and played seconds without I/O in `ui/src/player/playback.ts`: `data-model.md Playback.phase`, `data-model.md Playback.time`, `data-model.md Playback.askedFor`, `data-model.md Playback.playedSeconds` (T006)

**Checkpoint**: All tests of today pass. Nothing is visible yet.

---

## Phase 3: User Story 1 - Play a key point without leaving the gist (Priority: P1) 🎯 MVP

**Goal**: A press on a time or on "Play video" plays the video in Winnow, in the video's place.

**Independent Test**: At 800, 1440 and 3440 px, open three gists one after the other and play a key point of each. No tab is opened, each video starts
at the moment that was pressed, and the gist, the list and the transcript stay where they were.

### Tests for User Story 1 (write first)

- [X] T015 [P] [US1] Browser tests `US1_S1` and `US1_S8` in each layout: picture, "Play video" and "Watch on YouTube", for a gist, a waiting and a failed item; until a press no page loads anything but from Winnow and the pictures' server, and there is no frame (FR-031, SC-005), also when the address of a moment (`#t…`) is opened, in `tests/Winnow.E2E.Tests/Player/US1_PlayTests.cs`
- [X] T016 [US1] Browser tests `US1_S2`, `US1_S3` and `US1_S4`: from the picture, from a key point, a marked part among them, "What watching adds" and a line of the transcript; the address of the frame as in player.md; list, gist and transcript stand at the same pixel before and after (FR-011); jumping while it plays, is paused, and after the player's own controls, always without loading again; two quick presses, of which the last counts, in `tests/Winnow.E2E.Tests/Player/US1_PlayTests.cs`
- [X] T017 [P] [US1] Browser tests `US1_S5`, `US1_S6` and `US1_S7`: each kind of press of ui.md "Times", with mouse and keyboard, and the player pauses when a time is opened on YouTube; the names "Play from …"; the end of a video, with the focus in the player and elsewhere, in `tests/Winnow.E2E.Tests/Player/US1_TimesTests.cs`
- [X] T018 [P] [US1] Browser tests for the one player (research R3): three gists played, loaded once, no tab opened (SC-001), on a phone with the list between them; "Back" of the browser leads through the gists only; another gist chosen before the player answers, and nothing plays; an old message of the first video changes nothing; Settings, Rating and Check end playback and remove the frame, and so does going to the sign-in after the session has ended; the gist deleted here ends it, deleted elsewhere it goes on, in `tests/Winnow.E2E.Tests/Player/US1_OnePlayerTests.cs`
- [X] T019 [US1] Browser tests for "Watch on YouTube" (FR-008): at the second that plays, at the moment asked for before that, and at the beginning when nothing is open; the player pauses and the video is marked at once, in `tests/Winnow.E2E.Tests/Player/US1_TimesTests.cs`
- [X] T020 [P] [US1] Tests without a browser for the one player: made at the first press, given another video afterwards, also after a time without an open gist, stopped on closing, made anew after it was removed; a second time pressed before the player has answered; at most one at any time, in `ui/tests/player.test.ts`
- [X] T021 [US1] Change today's tests that expect a time to open YouTube, no button for playing, or the old picture: `tests/Winnow.E2E.Tests/Interface/US1_RateTests.cs` (`US1_S3`), `tests/Winnow.E2E.Tests/Interface/US1_ReadTests.cs`, `tests/Winnow.E2E.Tests/Interface/US1_FollowTests.cs`, `tests/Winnow.E2E.Tests/Interface/US2_ColumnsTests.cs` (shape of the place, `US2_S9`), `tests/Winnow.E2E.Tests/Interface/US2_ListBesideGistTests.cs` (without a gist the video's column is hidden and not away), `tests/Winnow.E2E.Tests/Interface/EverythingInEveryLayoutTests.cs`, `tests/Winnow.E2E.Tests/Tags/US1_LineTests.cs`. Only these expectations change, and no test goes away

### Implementation for User Story 1

- [X] T022 [US1] Implement the one player in `ui/src/player/player.ts`: `data-model.md Playback.itemId`, `data-model.md Playback.videoId`, playing, jumping, pausing, closing and removing (T020)
- [X] T023 [US1] Give `ui/src/gist/VideoPicture.vue` the row of ui.md and the shape of research R4, and let "Watch on YouTube" in `ui/src/gist/VideoLink.vue` and `ui/src/gist/opened.ts` lead to the current second and pause the player (T019)
- [X] T024 [US1] Build `ui/src/player/Player.vue`: picture or player in the same shape, the row, "Close player", name of the frame, and where the focus goes (ui.md "Focus"). It takes the place of `ui/src/gist/VideoPlace.vue`, which goes away
- [X] T025 [US1] Let `.video-column` in `ui/src/layout/Columns.vue` stand in every layout as long as the library is shown, without being made anew for another gist: hidden without an open gist, and on a phone until something is played (plan.md "Place in the document"). End playback on another gist and on a phone's list, and remove the player before the columns leave the document. An open player stands at the top of the gist on a phone until US2 (T015, T016, T018)
- [X] T026 [US1] Build `ui/src/gist/TimeLink.vue` with the one function that says what a press does (ui.md "Times"), use it in `ui/src/gist/Moments.vue`, and the function for the lines of `ui/src/gist/Transcript.vue` (T017)
- [X] T027 [US1] Give the line of the transcript that a key point led to its bar in the colour of the text and no yellow (research R8), in `ui/src/gist/Transcript.vue`, with a test in `tests/Winnow.E2E.Tests/Interface/US6_ScreenReaderTests.cs`
- [X] T028 [US1] Run `tests/Winnow.E2E.Tests/Player/` and `tests/Winnow.E2E.Tests/Interface/` in all three engines. Then take pictures of a gist before and while it plays, in all four layouts with invented gists, outside the repository, for the owner to look at, and let the owner try quickstart §3, rows 1 to 3, on a desktop with YouTube's real player. Write what happened into `specs/006-video-player/checklists/validation.md`, without models of devices, names of hosts, or what was watched

**Checkpoint**: Videos play in Winnow in the layouts with columns. A phone can play too, but the player scrolls away.

---

## Phase 4: User Story 2 - Play on my phone and keep reading (Priority: P1)

**Goal**: On a phone the player is docked under the bar while the gist scrolls below it.

**Independent Test**: On a screen 360 px wide, scroll to the fourth key point, press its time, scroll to the end of the gist and back, press another
time, and close the player. The player is whole and in sight all the time, and the text is at the same place after closing.

### Tests for User Story 2 (write first)

- [X] T029 [P] [US2] Tests for where the player stands: each row of the table in research R4 with its limits, and a tablet that is not a phone when it is turned, in `ui/tests/layout.test.ts`
- [X] T030 [P] [US2] Tests for `keepOnScreen` and the edge under a docked player: a block that stays, one that would be covered, one that is not whole at the lower end, one that is higher than what is left, none, and closing, in `ui/tests/place.test.ts`. The tests that are there stay as they are
- [X] T031 [P] [US2] Browser tests `US2_S1` to `US2_S6` at 360 × 740 and 440 × 956: the text runs below the player and not behind it; the first, a middle and the last key point are whole after pressing, and within one line after closing and after the end of the video (SC-006); a pause of more than 10 seconds changes nothing; a press in the transcript and "Play video" in the middle of a gist; the frame has `playsinline`, and full screen is allowed, in `tests/Winnow.E2E.Tests/Player/US2_DockedTests.cs`
- [X] T032 [P] [US2] Browser tests for YouTube's rules (FR-015): at least 200 × 200 px and nothing in front of any part, looked at with a grid of points, in the columns and docked, while scrolling and at every width from 320 px, in `tests/Winnow.E2E.Tests/Player/RulesTests.cs`

### Implementation for User Story 2

- [X] T033 [US2] Say how the player stands in `ui/src/layout/layout.ts` as `html[data-player]` (research R4), and add to `ui/src/layout/place.ts` the edge under a docked player, the new shape and `keepOnScreen` (T029, T030)
- [X] T034 [US2] Dock the player with styles only in `ui/src/layout/Columns.vue` and `ui/src/player/Player.vue`, with a class of its own on `.columns` and not `:has()` (research R4). Open and close it with `keepOnScreen`, and leave out the picture in `ui/src/gist/GistPage.vue` while it is open (T031, T032)
- [X] T035 [US2] Let the owner try this state on the real devices with YouTube's real player: quickstart §3, rows 1, 2, 3 and 6, and row 5 without turning. Write what happened into `specs/006-video-player/checklists/validation.md`, without models of devices, names of hosts, or what was watched

**Checkpoint**: The phone has what it needs most. T035 comes before following is built on it.

---

## Phase 5: User Story 3 - See which key point is playing (Priority: P1)

**Goal**: The current key point is highlighted and kept in sight, until the owner scrolls away.

**Independent Test**: With a gist of ten key points, start the third and let the video run into the fourth and fifth. Then scroll to the top while it
runs into the sixth, and press "Back to now".

### Tests for User Story 3 (write first)

- [ ] T036 [P] [US3] Tests for the current entry (data-model.md "Current entry"): before the first, half a second early, between two, two with the same time, a marked part of what watching adds, no entries, unknown time, and new entries after reprocessing, in `ui/tests/following.test.ts`
- [ ] T037 [P] [US3] Tests for `isInSight` and `show`: moves as little as needed, not at all when it is whole, to the beginning when it does not fit; the owner's scrolling is told, Winnow's own is not, in `ui/tests/place.test.ts`
- [ ] T038 [P] [US3] Browser tests `US3_S1`, `US3_S6`, `US3_S7`, `US3_S8` and `US3_S9`: highlight, "Now playing" and "Paused" within a second (SC-003); nothing is current before the video plays, while it stands still at the start as during an advertisement, and after closing, in `tests/Winnow.E2E.Tests/Player/US3_CurrentTests.cs`
- [ ] T039 [P] [US3] Browser tests `US3_S2` to `US3_S5` on a phone and a laptop: five changes in sight; scrolled away, and not a pixel moved; "Back to now" with its time, pressed and by scrolling back; one single long scroll directly after the player was docked stops following; list, transcript and focus never move (FR-022); no sliding, in `tests/Winnow.E2E.Tests/Player/US3_FollowTests.cs`
- [ ] T040 [US3] Browser tests for "Back to now" itself: in sight anywhere in the gist, never over the player, moves nothing when it comes and goes, at least 44 px high, focus afterwards on the current time (FR-021); the gist reprocessed while it plays, and a gist without key points, in `tests/Winnow.E2E.Tests/Player/US3_FollowTests.cs`

### Implementation for User Story 3

- [ ] T041 [P] [US3] Implement the current entry without I/O in `ui/src/gist/following.ts` (T036)
- [ ] T042 [US3] Add `isInSight`, `show` and the word that the owner scrolled to `ui/src/layout/place.ts` (T037)
- [ ] T043 [US3] Show the current entry in `ui/src/gist/Moments.vue`, only in the list "Key points": the colours for "now", the bar, the words and `aria-current`, without an announcement (FR-018, FR-035) (T038)
- [ ] T044 [US3] Build `ui/src/gist/BackToNow.vue`, and in `ui/src/gist/GistPage.vue` follow, stop and follow again as in data-model.md "Current entry" (T039, T040)

**Checkpoint**: The three stories with P1 work. This could be used on devices that are not turned.

---

## Phase 6: User Story 4 - Turn the device while it plays (Priority: P2)

**Goal**: The video goes on through every change of the window, and the page still follows.

**Independent Test**: Play a video and change the window through all four layouts and back. The position only ever goes forward, and the video is
loaded once.

### Tests for User Story 4 (write first)

- [ ] T045 [P] [US4] Browser tests `US4_S1` and `US4_S2`: through all four layouts, docked, beside and above, and back, while it plays and while it is paused: loaded once, no command to the player, the time never goes back (SC-004), in `tests/Winnow.E2E.Tests/Player/US4_TurnTests.cs`
- [ ] T046 [US4] Browser tests `US4_S3` and `US4_S4`: a phone on its side, also 308 px high, has player and row whole beside the text that scrolls; at six key points turned there and back, the current one is whole and the page still follows; turning does not count as scrolling away, in `tests/Winnow.E2E.Tests/Player/US4_TurnTests.cs`. The checks of T032 beside and above the text, in `tests/Winnow.E2E.Tests/Player/RulesTests.cs`
- [ ] T047 [US4] Browser tests for a low and narrow window (FR-014): at 320 × 180 the player stands at the top of the gist and scrolls with it, and pressing a time far down, or "Play video", brings it into sight before it is told to play (research R12), in `tests/Winnow.E2E.Tests/Player/US4_TurnTests.cs`
- [ ] T048 [P] [US4] Tests that scrolling counts as the owner's again two frames after the window changed its size, and that the place is told when it was found in a new shape, in `ui/tests/place.test.ts`

### Implementation for User Story 4

- [ ] T049 [US4] Add the styles for "beside", with a size of its own, and "above" in `ui/src/layout/Columns.vue` and `ui/src/player/Player.vue` (T045, T046)
- [ ] T050 [US4] Do not take scrolling for the owner's while the window changes its size, and tell when the place was found, in `ui/src/layout/place.ts`; show the current entry then in `ui/src/gist/GistPage.vue` (T046, T048)
- [ ] T051 [US4] Bring the player into sight before a start when it stands above the text, in `ui/src/gist/GistPage.vue` and `ui/src/gist/TimeLink.vue` (T047)

**Checkpoint**: Every layout has its player, and going from one to another changes nothing for the video.

---

## Phase 7: User Story 5 - A video that cannot be played here (Priority: P2)

**Goal**: Winnow says that it cannot play a video, and one press leads to YouTube at the right moment.

**Independent Test**: With a video whose maker does not allow embedding, press the time of a key point, and get from the message to YouTube at that
moment with one press.

### Tests for User Story 5 (write first)

- [ ] T052 [P] [US5] Tests with a clock of their own for the limits (research R7): data-model.md "Limits" for a new player and for one that is kept, and a blocked start; each is ended by playing, closing and another gist; neither limit holds once the video has played; a time pressed after a failure, in `ui/tests/player.test.ts`
- [ ] T053 [P] [US5] Browser tests `US5_S1`, `US5_S2` and `US5_S3` for 100, 101 and 150: the words of research R7, "Watch on YouTube" at that moment in one press (SC-007); then every time of this gist opens YouTube, has the name for it and marks the video at once, also after the message was closed, when the picture has no "Play video"; the focus as in ui.md; another gist is not concerned, and coming back begins anew (FR-025); the gist stays as it is (FR-026), in `tests/Winnow.E2E.Tests/Player/US5_NotHereTests.cs`
- [ ] T054 [US5] Browser tests `US5_S4`: no answer, a blocked address and another error, on a phone and a laptop; "Try again" makes a new frame and plays from the moment asked for; the focus as in ui.md; "Close player" brings the picture back, in `tests/Winnow.E2E.Tests/Player/US5_NotHereTests.cs`
- [ ] T055 [US5] Browser tests for the hint: when the browser reports a blocked start and when nothing happens, gone when it plays, told politely, at most two lines in the row at 320 px, while the messages of T053 and T054 are told at once, in `tests/Winnow.E2E.Tests/Player/US5_NotHereTests.cs`

### Implementation for User Story 5

- [ ] T056 [US5] Add the limits, `data-model.md Playback.hint`, "Try again" and `data-model.md Playback.refusedItemId` to `ui/src/player/player.ts` (T052)
- [ ] T057 [US5] Show the messages, the hint, the rows of ui.md for "refused" and "failed", the picture after a refusal, and where the focus goes, in `ui/src/player/Player.vue` and `ui/src/gist/VideoPicture.vue` (T053, T054, T055)
- [ ] T058 [US5] Let times lead to YouTube after a refusal, in `ui/src/gist/TimeLink.vue` and `ui/src/gist/Transcript.vue` (T053)

**Checkpoint**: No video is worse off than before this feature.

---

## Phase 8: User Story 6 - Playing counts as watching (Priority: P2)

**Goal**: What was really played has the watched mark.

**Independent Test**: Play an unwatched video for 2 seconds and close it: no mark. Play it for 4 seconds: the mark is there, also in the list of ratings
of an already rated video.

### Tests for User Story 6 (write first)

- [ ] T059 [P] [US6] Tests for when the mark is asked for: more than the number and not at it, once for each opening, added up over pauses and jumps, begun anew after closing and for another gist, 0 seconds, and a number that arrives only while it plays (research R10), in `ui/tests/player.test.ts`
- [ ] T060 [P] [US6] Browser tests `US6_S1` to `US6_S5` with the API as witness: marked, also in the list of ratings; not marked after less; loading, pause, a jump of a minute and standing still do not count; "Watch on YouTube" marks at once; another number of seconds in the settings (SC-008), in `tests/Winnow.E2E.Tests/Player/US6_WatchedTests.cs`
- [ ] T061 [US6] Browser tests `US6_S6`, and a mark that cannot be saved, which is shown and tried again as today (FR-029); no request says how long or up to where something was played (FR-030), in `tests/Winnow.E2E.Tests/Player/US6_WatchedTests.cs`

### Implementation for User Story 6

- [ ] T062 [US6] Ask for the mark from `ui/src/player/player.ts` with the function in `ui/src/api/items.ts` that is there (T059, T060, T061)

**Checkpoint**: All six stories work.

---

## Phase 9: Polish & Cross-Cutting Concerns

**Purpose**: Everything together in every layout, the documents, and the checks before a release.

- [ ] T063 [P] Add the new states to the walk through everything: playing, paused with "Back to now", the hint, refused, failed, docked and beside, in `tests/Winnow.E2E.Tests/Interface/EveryStateTest.cs`. `tests/Winnow.E2E.Tests/Interface/SizesTests.cs` and `tests/Winnow.E2E.Tests/Interface/US7_OnlyTheApiTests.cs` then look at them as well (FR-036)
- [ ] T064 [P] Go through the states of T063 with the accessibility check in light and dark, the player's frame included as far as it is Winnow's (SC-009), in `tests/Winnow.E2E.Tests/Interface/US6_AccessibilityTests.cs`
- [ ] T065 [P] Tests with the keyboard alone (FR-034): a time, "Play video", into the player and out of it with Tab, "Watch on YouTube", "Close player", "Back to now", with the focus always seen and in the order of ui.md, in `tests/Winnow.E2E.Tests/Interface/US6_KeyboardTests.cs`
- [ ] T066 [P] Add playing, the current key point, refused videos and the watched mark to `tests/Winnow.E2E.Tests/Interface/EverythingInEveryLayoutTests.cs`; it also shows that nothing of FR-037 is announced
- [ ] T067 [P] Write what [configuration.md](./contracts/configuration.md) lists into `docs/configuration.md` and `docs/deployment.md`, the headers of a proxy also into `deploy/examples/traefik/README.md`, and playing in Winnow into `README.md` (FR-033)
- [ ] T068 [P] Add notes about what this feature changes: `specs/003-owner-taste/spec.md` (FR-005a), `specs/004-interface-rearchitecture/spec.md` (FR-007, FR-013, FR-020, User Story 2 scenario 9), `specs/004-interface-rearchitecture/research.md` (R8, R14) and `specs/004-interface-rearchitecture/contracts/ui.md`
- [ ] T069 [P] Bring `docs/backlog.md` up to date: what is built, what the spec leaves for later (FR-037, archived copies, the phone's watch view), and the way to YouTube's script if the messages break (research R1)
- [ ] T070 Run `scripts/run-tests.sh`, `scripts/lint.sh`, `scripts/coverage.sh`, `scripts/container-smoke-test.sh` and `scripts/secret-scan.sh`. Every new line in `src/` is covered, or named under Complexity Tracking in `specs/006-video-player/plan.md`
- [ ] T071 Start the image of v0.5.0 with an invented library, then the new image on the same volume, and the old one again: nothing is lost, and gists open in all three. Write the result into `specs/006-video-player/checklists/validation.md`
- [ ] T072 Look whether YouTube's rules are newer than those of research R12 (quickstart §3, row 12), and write the result into `specs/006-video-player/checklists/validation.md`
- [ ] T073 Take pictures of every layout and state of T063 with invented gists, outside the repository, for the owner to look at, and write what the owner says into `specs/006-video-player/checklists/validation.md`
- [ ] T074 Let the owner go through quickstart §3 with the finished feature: a desktop, the iPad with Safari, the Android phone, an iPhone if there is one, and through the real proxy. Measure SC-002 there. Write what happened into `specs/006-video-player/checklists/validation.md`, without models of devices, names of hosts, or what was watched
- [ ] T075 Check the finished feature against the constitution, and add the result and anything that was built differently to `specs/006-video-player/plan.md`

---

## Dependencies & Execution Order

### Phases

- **Setup** (T001) → **Foundational** (T002–T014) → stories → **Polish** (T063–T075)
- **US1** (T015–T028) needs only the foundation.
- **US2** (T029–T035) needs the player in its one place (T024, T025).
- **US3** (T036–T044) needs the player (T022) and the edge under it (T033).
- **US4** (T045–T051) needs `data-player` (T033) and following (T044).
- **US5** (T052–T058) and **US6** (T059–T062) need only US1.

### Inside the phases

- Tests first, and they fail; then rules without I/O, player, parts of the page, layout.
- T010 needs T009, and T012 needs T010. T013 and T014 need nothing of the server.
- T022 needs T013 and T014. T024 needs T022 and T023. T025 needs T024. T026 needs T022.
- T034 needs T033. T035 needs T034 and stops the work until the owner has tried it.
- T044 needs T041, T042 and T043. T050 needs T042 and T049. T051 needs T049.
- T057 and T058 need T056. T062 needs T012.
- T056 and T062 both change `player.ts`, and T042 and T050 both change `place.ts`: do these one after the other. The same
  goes for tests in one file: T016 after T015, T019 after T017, T040 after T039, T046 and T047 after T045, T054 and T055 after T053, T061 after T060,
  and T020, T052 and T059 in this order.

### Parallel examples

- **Foundation**: T002 to T007 together, T008 beside them; then T011, T013 and T014 beside T009, T010 and T012.
- **US1**: T015, T017, T018 and T020 together; then T023 beside T022.
- **US2**: T029 to T032 together.
- **US3**: T036 to T039 together, then T041 beside T042.
- **US4**: T045 and T048 together.
- **US5 and US6**: T052 and T053 together, T060 beside them.
- **Polish**: T063 and T065 to T069 together, then T064.

---

## Implementation Strategy

**MVP**: Phases 1 to 3. Videos play in Winnow on every layout with columns. It is a whole feature by itself on a computer or tablet.

**It is not released alone**: a player without a way out for refused videos and without the watched mark does less than today's links (spec, User
Scenarios). All six stories are merged together.

**Where to stop and look**, and what only the owner can do:

| After | The owner |
|---|---|
| T028 | Looks at the pictures of all four layouts, and tries the real player on a desktop |
| T035 | Tries the docked player on a real phone and Safari, before US3 starts |
| T062 | Can try everything together |
| T074 | Goes through quickstart §3 on real devices, before the release |

---

## Where each requirement is built and proven

| Requirement | Built | Proven |
|---|---|---|
| FR-001 to FR-003 | T022, T023, T024 | T015, T016, T017, T018 |
| FR-004, FR-005 | T026 | T016, T017 |
| FR-006, FR-007 | T022, T025 | T016, T018, T020 |
| FR-008 | T023 | T017, T019 |
| FR-009 | T022, T024 | T017 |
| FR-010 | T013, T024 | T016, T031 |
| FR-011 | T023, T024, T025 | T016 |
| FR-012, FR-013 | T033, T034 | T029, T030, T031 |
| FR-014 | T049, T051 | T046, T047 |
| FR-015 | T024, T034, T049 | T032, T046, T047 |
| FR-016 | T025, T049 | T045 |
| FR-017, FR-018 | T041, T043 | T036, T038 |
| FR-019, FR-020 | T042, T044, T050 | T037, T039, T046, T048 |
| FR-021, FR-022 | T044 | T039, T040 |
| FR-023, FR-024 | T056, T057 | T052, T053, T054, T055 |
| FR-025, FR-026 | T056, T058 | T053 |
| FR-027 | T014, T062 | T006, T059, T060 |
| FR-028 | T009 | T002 |
| FR-029, FR-030 | T062 | T061 |
| FR-031 | T022 | T015 |
| FR-032 | T011, T013 | T004, T005, T007 |
| FR-033 | T067 | T074 |
| FR-034, FR-035 | T024, T043, T044 | T017, T038, T064, T065 |
| FR-036 | T010, T012 | T003, T063 |
| FR-037, FR-038 | T024 | T021, T066 |
| FR-039 | T008 | T008, T070 |
| SC-001 | T022, T026 | T018, T031 |
| SC-002 | T013, T022 | T074 |
| SC-003 | T014, T041 | T038 |
| SC-004 | T025, T049 | T045 |
| SC-005 | T022 | T015 |
| SC-006 | T033, T034 | T031 |
| SC-007 | T057 | T053 |
| SC-008 | T014, T062 | T060 |
| SC-009 | T043, T057 | T064 |

| Scenario | Test |
|---|---|
| US1-S1, US1-S8 | T015 |
| US1-S2 to US1-S4 | T016 |
| US1-S5 to US1-S7 | T017 |
| US2-S1 to US2-S6 | T031 |
| US3-S1, US3-S6 to US3-S9 | T038 |
| US3-S2 to US3-S5 | T039 |
| US4-S1, US4-S2 | T045 |
| US4-S3, US4-S4 | T046 |
| US5-S1 to US5-S3 | T053 |
| US5-S4 | T054 |
| US6-S1 to US6-S5 | T060 |
| US6-S6 | T061 |

---

description: "Task list for 007-marked-points"
---

# Tasks: Play Only the Marked Points

**Input**: Design documents from `/specs/007-marked-points/`

**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md),
[contracts/ui.md](./contracts/ui.md), [quickstart.md](./quickstart.md)

**Tests**: REQUIRED (constitution, Principle V). In each phase the test tasks come first and must fail before the implementation starts. Acceptance
tests are named `US{n}_S{m}_{Description}` after the scenario they prove. They are in `tests/Winnow.E2E.Tests/Marked/`, because earlier specs use the
same numbers.

**Organization**: By user story: US1 and US2 (P1), US3 and US4 (P2).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependency on unfinished tasks)
- **[Story]**: The user story the task belongs to (US1–US4)
- Field rules are cited as `data-model.md Entity.field` and are not restated

## Path Conventions

From [plan.md](./plan.md#project-structure). "ui.md" is [contracts/ui.md](./contracts/ui.md). "The stand-in" is the page that takes the place of
YouTube's player in tests: `tests/Winnow.E2E.Tests/Player/stand-in.html` with `StandIn.cs`. "006" is `specs/006-video-player/`.

## Rules for every task

- Everything stays on one branch and is merged once, after the last task. The branch of 006's closing notes, `docs/006-complete`, is merged before it.
- Nothing in `src/` changes, and no dependency is added. If a task seems to need either, stop and say so.
- No default test calls YouTube. Only T027, T045, T054 and T056 use the real player, by hand.
- Gists in tests and pictures are invented, and real videos are freely licensed ones (FR-029).
- `ui/src/player/youtube.ts` stays the only file that knows YouTube's messages, and `ui/src/layout/place.ts` the only one that sets a scroll position.
- `ui/src/player/player.ts` knows neither the API nor gists. The player's frame is never moved in the document.
- Browser tests run in all engines of `WINNOW_BROWSERS`, and wait for a state and never for a time. No test waits for a whole part: it moves the video
  to just before the end.
- What the tests of 004 and 006 expect today changes only where T023, T031, T036 and T044 say so. T046 to T049 add to them.
- After a change in `ui/`, build it before the browser tests.

---

## Phase 1: Setup

**Purpose**: A known starting point. The feature needs no new project, package or tool.

- [X] T001 Run `scripts/run-tests.sh` (with `WINNOW_TEST_POSTGRES` and all three engines) and `scripts/lint.sh` on the unchanged code, and record anything that already fails in `specs/007-marked-points/checklists/validation.md`

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Winnow knows the parts of a gist and whether the owner has moved the video, and tests can make a player slow or silent.

**⚠️ CRITICAL**: No user story starts before this phase is complete.

### Tests (write first)

- [X] T002 [P] Tests without a browser for data-model.md "Marked part" (FR-004): marks on key points and on what watching adds, in the order of the video; filler before the next entry; unmarked substance ends nothing; two marks with the same time; nothing after the last one; no list of additions at all; the part at a time, half a second early and at its very end; the length of all parts with and without a known length of the video; the words for 59, 60, 89 and 90 seconds, in `ui/tests/marked.test.ts`
- [X] T003 [P] Tests without a browser for data-model.md "The owner has moved it": back and ahead by more and by less than half a second; a message that comes 5 seconds late while it played, and the same after a pause; double speed; standing still; never while the player is on its way to where Winnow sent it, in `ui/tests/playback.test.ts`
- [X] T004 Teach the stand-in what research R7 lists: say nothing for some seconds and play on; take some seconds for a jump and say the old time meanwhile; tell which stretches it has played, in `tests/Winnow.E2E.Tests/Player/stand-in.html` and `tests/Winnow.E2E.Tests/Player/StandIn.cs`, with tests in `tests/Winnow.E2E.Tests/Player/StandInTests.cs`. What it does today stays as it is
- [X] T005 Write the common base of the new tests in `tests/Winnow.E2E.Tests/Marked/MarkedTest.cs`, on top of `PlayerTest`: a gist with the parts 1:40–2:10 (ends with filler), 3:20–3:50 and 3:50–6:40 (the last two touch); one whose only marked point is the last entry, so that it ends with the video; one without marks; and what the tests share, such as "the video has played nothing but these stretches"

### Implementation

- [X] T006 [P] Implement the parts without I/O in `ui/src/player/marked.ts`: `data-model.md Marked part.start`, `data-model.md Marked part.end`, the part at a time, the length and its words (T002)
- [X] T007 [P] Let `ui/src/player/playback.ts` say whether the owner has moved the video since the last message (T003)
- [X] T008 Make the height of all that is under the video one number in the styles, today that of the row, and derive the size of the docked player and the margin for the focus from it, in `ui/src/gist/VideoPicture.vue` and `ui/src/layout/Columns.vue`. Nothing looks different, and every test of 006 passes unchanged

**Checkpoint**: All tests of today pass. Nothing is visible yet.

---

## Phase 3: User Story 1 - Play only what is worth it (Priority: P1) 🎯 MVP

**Goal**: One press plays all marked parts one after the other, and then the picture is back.

**Independent Test**: With a gist that has three marked points, at 360 and 1440 px, press the button once and touch nothing. The three parts play in
the order of the video, nothing between them is heard, and the picture is back after the last one.

### Tests for User Story 1 (write first)

- [X] T009 [P] [US1] Tests without a browser for playing parts: starts at the first; goes to the next with one command, and without `beforeStart`, which would scroll; no command between two that touch; closed after the last; a message that comes late; a jump that takes 8 seconds while the old time is still said, which skips nothing (`hasBegun`), ahead and back; silence over a whole part of 3 seconds, and for 25 seconds after a press in the middle of a part, after which the next one plays, in `ui/tests/player.test.ts`
- [X] T010 [P] [US1] Tests that no entry at or after the end of the part that plays is the current one, nor half a second before that end, and that nothing changes for the whole video (FR-018), in `ui/tests/following.test.ts`
- [X] T011 [P] [US1] Browser tests `US1_S1`, `US1_S7` and `US1_S8` in each layout: both buttons, their order, number and minutes; the name for a screen reader at 320 and 360 px, where less is to be seen; no minutes when the length of the video is unknown and needed; the button is there when the owner's verdict is another one than the suggested Skim, and not when only the owner says Skim; nothing about it without marks (FR-001, FR-002, SC-007), in `tests/Winnow.E2E.Tests/Marked/US1_ButtonTests.cs`
- [X] T012 [P] [US1] Browser tests `US1_S2` to `US1_S6` and `US1_S9` on a phone and a laptop: one press plays all parts and less than a second of anything else (SC-001, SC-002); loaded once; the current entry is never the one after a part; a page that follows shows each new one; afterwards the picture with both buttons, for a last part that ends before the video and for one that ends with it; the player has the focus after the press, in `tests/Winnow.E2E.Tests/Marked/US1_PartsTests.cs`
- [X] T013 [P] [US1] Browser tests for what can go wrong (spec, Edge Cases): silence for 5 seconds over the end of a part, and over a whole part of 3 seconds; a jump that takes 5 seconds; a player that stands still within a part, as during an advertisement; double speed; a browser that wants a press; a video that YouTube refuses, with "Watch on YouTube" at the first marked point and neither play button afterwards. The watched mark counts as with the whole video, and no request to Winnow says what was played (FR-025), in `tests/Winnow.E2E.Tests/Marked/US1_TroubleTests.cs`

### Implementation for User Story 1

- [X] T014 [P] [US1] Leave out entries that begin at or after the end of the part that plays, in `ui/src/gist/following.ts` (T010)
- [X] T015 [US1] Play the parts in `ui/src/player/player.ts`: `data-model.md Way of playing.part` and `data-model.md Way of playing.hasBegun`, "Play the N marked points", and the rows of the table "Way of playing" for what the player says. The parts are handed in as the watched mark is (T009, T013)
- [X] T016 [US1] Hand the parts of the open gist to the player in `ui/src/player/Player.vue`, and the part that plays to the current entry in `ui/src/gist/GistPage.vue` (T012)
- [X] T017 [US1] Add the second button with its words, and the second row in columns, to `ui/src/gist/VideoPicture.vue`, and the short words to `ui/src/gist/VideoLink.vue`, as in ui.md "The row" and "Words" (T011). In columns, `ui/src/player/Player.vue` has the height of two rows from now on, so that nothing moves

**Checkpoint**: The marked points play. There is no way yet to change one's mind, so this is not used without the next phase.

---

## Phase 4: User Story 2 - Change my mind while it plays (Priority: P1)

**Goal**: The owner sees what plays, switches with one press, and skips forwards and back. Winnow never moves the video away from what they chose.

**Independent Test**: Start the marked points, press "Whole video" in the first part and let it run past its end. Then press "Marked points" between
two parts, then the time of an unmarked key point. The video is loaded once, and Winnow never moves it away from what was pressed last.

### Tests for User Story 2 (write first)

- [X] T018 [P] [US2] Tests without a browser for every row of data-model.md "Way of playing" that T009 does not have: playing, paused, and before the first message; "Next" three times quickly; "Previous" at 2 and at 4 seconds, in the first part, and right after a press of a time 40 seconds into a part, which begins again; the whole video plays through marked parts and gets other ones meanwhile, and stays the whole video; "Marked points" within, between and after the parts; the owner moves the video in the player; "Try again" in the second part; other parts, the same ones and none while it plays, without a command to the player (FR-024), in `ui/tests/player.test.ts`
- [X] T019 [P] [US2] Browser tests `US2_S1` to `US2_S7` and `US2_S9` to `US2_S11` on a phone and a laptop: the words of the switch and which button is pressed; no command to the player when nothing has to move (FR-010); a press of a time, and a move with the player's own controls, within a part and out of it (SC-004); "Next" in the last part stays, keeps the focus and does nothing; neither "Previous" nor "Next" with the whole video; "Play video" and another gist begin with the whole video again (FR-011), in `tests/Winnow.E2E.Tests/Marked/US2_SwitchTests.cs`
- [X] T020 [P] [US2] Browser tests `US2_S8` and for changes from outside: through all four layouts, docked, beside and above, playing and paused, loaded once and with the same choice (FR-012); a new suggestion with other marks and with none, and a reprocessed gist, while it plays (FR-024); "Try again" after a failure in the second part, in `tests/Winnow.E2E.Tests/Marked/US2_ChangesTests.cs`
- [X] T021 [P] [US2] Browser tests that nothing moves in columns (FR-017): player, transcript, list and gist at the same pixel closed, with marked points, with the whole video, and closed again, at 768, 820, 1440 and 3440 px, for a gist with and one without marks, in `tests/Winnow.E2E.Tests/Marked/SamePlaceTests.cs`
- [X] T022 [US2] Browser tests for the row of a phone at 320, 360, 393 and 440 px, on its side at 740 × 360 and 640 × 320, and at 320 × 180: every control is whole, at least 44 × 44 px and beside the next one, also with letters 15% wider (research R4); the names are complete where the words are short; the hint takes the place of the first three controls; nothing lies on the player, and at least a third of the height is left for the text, in `tests/Winnow.E2E.Tests/Marked/SamePlaceTests.cs`
- [X] T023 [US2] Change today's tests where they fail only because a gist with marks has a switch and a second row, such as the row of the hint in `tests/Winnow.E2E.Tests/Player/US5_NotHereTests.cs`. For a gist without marks they stay as they are, and no test goes away. `tests/Winnow.E2E.Tests/Interface/EverythingInEveryLayoutTests.cs` counts one button for a Skip, which has no marks: that has to pass unchanged (SC-007)

### Implementation for User Story 2

- [X] T024 [US2] Add the switch, "Next", "Previous", a press of a time while parts play, "Try again" and parts that change to `ui/src/player/player.ts`, after the table of data-model.md "Way of playing" (T018)
- [X] T025 [US2] Build `ui/src/player/PlayRow.vue`: "Previous marked point", "Next marked point" and the switch "What plays", as in ui.md "Controls", with where the focus goes when the first two go away (T019)
- [X] T026 [US2] Put it into `ui/src/player/Player.vue`, with one row on a phone, two in columns, the hint in its place, the narrow rows of ui.md and the wide one at 400% zoom, and tell the player when the parts of the open gist change (T020, T021, T022)
- [ ] T027 [US2] Run `tests/Winnow.E2E.Tests/Marked/` and `tests/Winnow.E2E.Tests/Player/` in all three engines. Then let the owner try quickstart §3, rows 1 to 7, with YouTube's real player on a desktop and a phone, because parts that lie minutes apart could not be tried in the plan (research R1). Write what happened into `specs/007-marked-points/checklists/validation.md`, without models of devices, names of hosts, or what was watched. US3 and US4 do not wait for this, the release does

**Checkpoint**: Both stories with P1 work. This is the first state that is of use.

---

## Phase 5: User Story 3 - See where the good parts are (Priority: P2)

**Goal**: A strip under the video shows where key points and marked parts are, and plays from where it is pressed.

**Independent Test**: With a gist of ten key points, three of them marked, compare the strip at 360, 800, 1440 and 3440 px with the times in the list,
play through two key points, and press the strip at the third marked part.

### Tests for User Story 3 (write first)

- [X] T028 [P] [US3] Tests without a browser for what a press on the strip means (research R5): the beginning, the middle and just before the end of a marked part; between two entries, nearer to the one or the other; before the first and after the last; two entries with the same time, in `ui/tests/marked.test.ts`
- [X] T029 [P] [US3] Browser tests `US3_S1` to `US3_S4` in each layout: every entry at its place and every part with its length, at most 1% off (SC-005), before and while it plays; the current entry is that of the list, also at the end of a part; pressed with and without marked points playing, and after a refusal, when it opens YouTube there; each kind of entry can be told apart without colours (FR-014); 15 entries at 360 px can each be seen; no strip when the length of the video is unknown; at least 24 px high, hidden from screen readers and without a stop for Tab (FR-016), in `tests/Winnow.E2E.Tests/Marked/US3_StripTests.cs`
- [X] T030 [P] [US3] Browser tests `US3_S5`: docked at 360 × 740 with the strip, and at 360 × 480 and 360 × 499 without it; beside at 740 × 360 with it, and at 640 × 320 without it; above at 320 × 180 with it. Nothing lies on the player, all controls are whole, and at least a third of the height is left for the text (FR-013), in `tests/Winnow.E2E.Tests/Marked/US3_StripOnPhoneTests.cs`
- [X] T031 [US3] Change today's tests that count 52 px under the video to 76 px where there is a strip: `tests/Winnow.E2E.Tests/Player/US2_DockedTests.cs`, and `tests/Winnow.E2E.Tests/Player/RulesTests.cs` if its smallest windows need it. The limits in `ui/tests/layout.test.ts` stay

### Implementation for User Story 3

- [X] T032 [P] [US3] Add what a press on the strip means to `ui/src/player/marked.ts` (T028)
- [X] T033 [US3] Build the strip in `ui/src/gist/Timeline.vue` as in ui.md "The strip". A press does what `useTimes` in `ui/src/gist/opened.ts` does for a time, also after a refusal (T029)
- [X] T034 [US3] Put the strip under the picture in `ui/src/gist/VideoPicture.vue` and under the player in `ui/src/player/Player.vue`, add its 24 px to the number of T008, keep its room in columns before the gist is there, and leave it out in the low windows of ui.md (T021, T030, T031)

**Checkpoint**: The strip is there in every layout, and nothing moves in columns.

---

## Phase 6: User Story 4 - Read along in the transcript (Priority: P2)

**Goal**: The line that is being spoken is highlighted, and the transcript goes along until the owner scrolls away.

**Independent Test**: At 1440 px, start a key point in the middle of a video. The transcript is at that line and goes along for a minute. Scroll it to
its beginning, wait, and press its "Back to now". The gist does not move at any time because of the transcript. Then the same on a phone with the
transcript opened.

### Tests for User Story 4 (write first)

- [X] T035 [P] [US4] Tests for `showAhead`: nothing moves while the block and all up to the last one are in sight; otherwise the block goes to the upper edge; fewer than three lines after it; Winnow's own movement is not taken for the owner's, in `ui/tests/place.test.ts`
- [X] T036 [P] [US4] Tests for data-model.md "Current line": before the first line, a pause of the captions, half a second early, two lines in one second, paused, in `ui/tests/following.test.ts`. Change the tests that look for the line a key point led to, where they count on the value of `aria-current` (ui.md "The transcript"): `tests/Winnow.E2E.Tests/Interface/US6_ScreenReaderTests.cs`
- [X] T037 [P] [US4] Browser tests `US4_S1` to `US4_S4` and `US4_S7` on a tablet, a laptop and at 21:9: 20 lines followed with the next three always in sight, and moved less often than with every line; the transcript goes along with a time, "Play video", the strip, "Next", "Previous" and the switch (FR-021); scrolled away, and not a pixel moved; "Back to now" with its time, by pressing and by scrolling back, and the focus afterwards; the marks of the current line and of the one a key point led to, also both on one line; an address with a moment while nothing plays, in `tests/Winnow.E2E.Tests/Marked/US4_TranscriptTests.cs`
- [X] T038 [US4] Browser tests that gist and transcript follow or stand still independently (FR-022): each scrolled away while the other follows, each with its own "Back to now", through all layouts with columns, and never a movement of the list or the focus, in `tests/Winnow.E2E.Tests/Marked/US4_TranscriptTests.cs`
- [X] T039 [P] [US4] Browser test with 8,000 lines, three hours long (SC-006): the right line within a second, also right after a jump to a line that is not drawn yet, and a press is answered at most 100 ms later while the transcript follows than while no video is open: the median of ten presses each on "About this gist", in the same run, in `tests/Winnow.E2E.Tests/Marked/US4_SpeedTests.cs`
- [X] T040 [P] [US4] Browser tests `US4_S5` and `US4_S6` on a phone (FR-023): the page follows the key points, the transcript or nothing, by what is in sight, and the key points if both are; a page that follows the transcript goes along with "Next" and the strip, and one that follows the key points stays with them; starting a video neither opens the transcript nor moves the page to it; one "Back to now", only while neither is in sight, with the time of where it leads; the transcript closed while it is followed; the phone turned, in `tests/Winnow.E2E.Tests/Marked/US4_PhoneTests.cs`

### Implementation for User Story 4

- [X] T041 [US4] Take following and "Back to now" out of `ui/src/gist/GistPage.vue` into `ui/src/gist/follow.ts` without changing what they do. Every test of 006 passes unchanged
- [X] T042 [P] [US4] Add `showAhead` to `ui/src/layout/place.ts` (T035)
- [X] T043 [US4] Highlight the current line in `ui/src/gist/Transcript.vue` as in ui.md "The transcript", with the rule of `ui/src/gist/following.ts`, and let the page ask for a line and have it drawn (T036, T037)
- [X] T044 [US4] Let `ui/src/gist/TranscriptColumn.vue` follow with `ui/src/gist/follow.ts` and `showAhead`, go along with everything that sends the video somewhere, which `ui/src/player/player.ts` tells, and have its own `ui/src/gist/BackToNow.vue` with its room at the end (T037, T038, T039). Change the two tests of 006 that expect the transcript to stand still (006 FR-011, FR-022): `US1_S3` in `tests/Winnow.E2E.Tests/Player/US1_PlayTests.cs` and `Only_the_gist_moves_at_once_and_the_focus_stays` in `tests/Winnow.E2E.Tests/Player/US3_FollowTests.cs`
- [ ] T045 [US4] Decide on a phone between key points and transcript in `ui/src/gist/GistPage.vue` (T040). Then let the owner read along on a phone (quickstart §3, row 9). If it does not work well there, it can go away again without touching the rest, and the owner decides (plan.md "Risks"). In that case FR-023, US4-S5 and US4-S6 are changed in the spec first, then the code

**Checkpoint**: All four stories work.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Everything together in every layout, the documents, and the checks before a release.

- [ ] T046 [P] Add the new states to the walk through everything: a gist with marks before it plays, marked points playing, in the last part, paused, the whole video, the hint, and the transcript with its "Back to now", in `tests/Winnow.E2E.Tests/Interface/EveryStateTest.cs`. `tests/Winnow.E2E.Tests/Interface/SizesTests.cs`, `tests/Winnow.E2E.Tests/Interface/US6_AccessibilityTests.cs` in light and dark (SC-008) and `tests/Winnow.E2E.Tests/Interface/US7_OnlyTheApiTests.cs` (FR-027) then look at them as well
- [ ] T047 [P] Tests with the keyboard alone (FR-026): both play buttons, "Previous", "Next", the switch, both "Back to now", in the order of ui.md and with the focus always seen and never lost, in `tests/Winnow.E2E.Tests/Interface/US6_KeyboardTests.cs`
- [ ] T048 [P] Tests that neither the next part nor the next line is read out or moves the focus, and that a screen reader finds the current line, the switch and which part plays (FR-020, FR-026), in `tests/Winnow.E2E.Tests/Interface/US6_ScreenReaderTests.cs`
- [ ] T049 [P] Add playing the marked points and the current line to `tests/Winnow.E2E.Tests/Interface/EverythingInEveryLayoutTests.cs`; it also shows that nothing of FR-028 is announced
- [X] T050 [P] Describe playing the marked points, the strip and following the transcript in `README.md`, and what was built differently from the design research in `docs/design/interface-redesign/README.md`
- [X] T051 [P] Add notes about what this feature changes: `specs/006-video-player/spec.md` (FR-003, FR-011, FR-020, FR-021, FR-022, FR-037), `specs/006-video-player/data-model.md` (the current entry while a part plays, and following on a phone), `specs/006-video-player/contracts/ui.md`, and `specs/006-video-player/contracts/player.md` (what the stand-in has learned)
- [X] T052 [P] Bring `docs/backlog.md` up to date: what is built, and what the spec leaves for later (FR-028, the phone's watch view, buttons for 10 seconds and speed)
- [ ] T053 Run `scripts/run-tests.sh`, `scripts/lint.sh`, `scripts/container-smoke-test.sh` and `scripts/secret-scan.sh`. Nothing is skipped, and `git diff main -- src` is empty
- [ ] T054 Measure SC-003 on the freely licensed video of the plan or, if the sandbox does not play it, let the owner do it with T056 (quickstart §3, row 11): the minutes on the button and the time that the parts really take. Write the result into `specs/007-marked-points/checklists/validation.md`
- [ ] T055 Take pictures of the states of T046 in every layout, in light and dark, with invented gists and outside the repository, for the owner to look at, and write what the owner says into `specs/007-marked-points/checklists/validation.md`
- [ ] T056 Let the owner go through quickstart §3 with the finished feature: a desktop, Safari and a phone. SC-002 is measured there. Write what happened into `specs/007-marked-points/checklists/validation.md`, without models of devices, names of hosts, or what was watched
- [ ] T057 Check the finished feature against the constitution, and add the result and anything that was built differently to `specs/007-marked-points/plan.md`

---

## Dependencies & Execution Order

### Phases

- **Setup** (T001) → **Foundational** (T002–T008) → stories → **Polish** (T046–T057)
- **US1** (T009–T017) needs only the foundation.
- **US2** (T018–T027) needs US1: there is nothing to switch without it. Neither is released without the other.
- **US3** (T028–T034) needs the parts (T006) and the rows (T017, T026).
- **US4** (T035–T045) needs only the foundation and the part in the current entry (T014). Its tests with the strip, "Next" and the switch need US2 and
  US3, so these come last if US4 is built first.

### Inside the phases

- Tests first, and they fail; then rules without I/O, player, parts of the page, layout.
- T005 needs T004. T006, T007 and T008 need nothing of each other.
- T015 needs T006 and T007. T016 needs T014 and T015. T017 needs T006 and T008.
- T024 needs T015. T026 needs T024 and T025. T027 needs T026.
- T033 needs T032. T034 needs T033.
- T041 comes before T044 and T045. T044 needs T042 and T043, T045 needs T044.
- T055 needs T046. T056 needs T053. T057 is the last one.
- Several tasks change `player.ts` (T015, T024, T044), `Player.vue` (T016, T017, T026, T034), `VideoPicture.vue` (T008, T017, T034) and `GistPage.vue`
  (T016, T041, T045): do these one after the other. The same goes for tests in one file: T018 after T009, T022 after T021, T028 after T002, T036 after
  T010, T038 after T037, and T048 after T036.

### Parallel examples

- **Foundation**: T002, T003 and T004 together; then T006, T007 and T008 beside T005.
- **US1**: T009 to T013 together; then T014 beside T015.
- **US2**: T018 to T021 together, then T022 and T023.
- **US3**: T028, T029 and T030 together; then T032 beside T031.
- **US4**: T035, T036, T037, T039 and T040 together; then T042 beside T041.
- **Polish**: T046 to T052 together.

---

## Implementation Strategy

**MVP**: Phases 1 to 4. US1 alone shows that it works, but a video that jumps by itself needs a way to stop that, so US1 and US2 are one step.

**Then** US3 and US4 in either order. Each of them can be left out without touching the others, and within US4 the phone (T040, T045) can be left out
as well. What is left out is taken out of the spec first.

**One release**: everything is merged together, unless the owner wants the marked points sooner. Then the merge after T027 needs T046 to T053 for what
is there.

**Where to stop and look**, and what only the owner can do:

| After | The owner |
|---|---|
| T027 | Tries the marked points with YouTube's real player on a desktop and a phone |
| T045 | Reads along on a phone, and decides whether following the transcript there stays |
| T055 | Looks at the pictures of every state |
| T056 | Goes through quickstart §3 on real devices, before the release |

---

## Where each requirement is built and proven

| Requirement | Built | Proven |
|---|---|---|
| FR-001, FR-002 | T006, T017 | T002, T011 |
| FR-003 | T006, T015 | T009, T012 |
| FR-004 | T006 | T002, T012 |
| FR-005 | T015 | T009, T012, T013 |
| FR-006 | T015 | T009, T012 |
| FR-007 | T015, T024 | T018, T019 |
| FR-008 | T025, T026 | T019, T022 |
| FR-009 | T007, T024 | T003, T018, T019 |
| FR-010, FR-011 | T024 | T018, T019 |
| FR-012 | T024, T026 | T018, T020 |
| FR-012a | T024, T025 | T018, T019, T022 |
| FR-013 | T033, T034 | T029, T030 |
| FR-014, FR-016 | T033 | T029 |
| FR-015 | T032, T033 | T028, T029 |
| FR-017 | T017, T026, T034 | T021, T022, T030 |
| FR-018 | T014, T016 | T010, T012 |
| FR-019 | T043 | T036, T037 |
| FR-020 | T043 | T037, T048 |
| FR-021 | T042, T044 | T035, T037 |
| FR-022 | T044 | T037, T038 |
| FR-023 | T045 | T040 |
| FR-024 | T024, T026 | T018, T020 |
| FR-025 | T015 | T013 |
| FR-026 | T025, T043, T044 | T046, T047, T048 |
| FR-027 | T016 | T046, T053 |
| FR-028 | T017, T026 | T049 |
| FR-029 | T004, T005 | T053, T055 |
| SC-001 | T015, T017 | T012 |
| SC-002 | T015 | T012, T056 |
| SC-003 | T006 | T002, T054 |
| SC-004 | T024 | T018, T019 |
| SC-005 | T033 | T029 |
| SC-006 | T043, T044 | T037, T039 |
| SC-007 | T017, T026 | T011, T023 |
| SC-008 | T025, T033, T043 | T046 |

| Scenario | Test |
|---|---|
| US1-S1, US1-S7, US1-S8 | T011 |
| US1-S2 to US1-S6, US1-S9 | T012 |
| US2-S1 to US2-S7, US2-S9 to US2-S11 | T019 |
| US2-S8 | T020 |
| US3-S1 to US3-S4 | T029 |
| US3-S5 | T030 |
| US4-S1 to US4-S4, US4-S7 | T037 |
| US4-S5, US4-S6 | T040 |

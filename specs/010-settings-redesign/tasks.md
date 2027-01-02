---

description: "Task list for 010-settings-redesign"
---

# Tasks: Settings That Are Easy to Find and Easy to Grow

**Input**: Design documents from `/specs/010-settings-redesign/`

**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [contracts/ui.md](./contracts/ui.md),
[contracts/settings.md](./contracts/settings.md), [quickstart.md](./quickstart.md)

**Tests**: REQUIRED (constitution, Principle V). Browser tests of the groups are in `tests/Winnow.E2E.Tests/Settings/`, because spec 004 uses the same
story numbers in `Interface/`.

## Rules for every task

- Everything stays on the branch `010-settings-redesign` and is merged once, after the last task, when the owner says yes.
- No package, table, migration, API or setting is added.
- `ui/src/settings/groups.ts` stays the only list of groups.

## Phase 1: The list of groups (US1, US3)

- [x] T001 [US3] `ui/tests/settings.test.ts`: the groups in their order, with unique addresses, names and lines
- [x] T002 [US3] `ui/src/settings/groups.ts`: the list of groups
- [x] T003 [US1] `ui/src/settings/SettingsList.vue`, `SettingsFrame.vue`, `SettingsHome.vue`, `GroupPage.vue`; routes under `/settings` built from the list
- [x] T004 [US1] `ui/src/layout/announce.ts`: the focus stays in the list of groups, as in the list of gists
- [x] T005 [US1] `src/Winnow.Web/Shell.cs` and `tests/Winnow.Web.Tests/ShellTests.cs`: `/settings/{group}` and `/taste/ratings` are pages
- [x] T006 [P] [US1] `ui/src/settings/AddingVideos.vue` as a group
- [x] T007 [US1] `tests/Winnow.E2E.Tests/Settings/US1_GroupsTests.cs`

## Phase 2: The ratings on their own page (US2)

- [x] T008 [US2] `ui/src/settings/TasteSettings.vue`: the taste with the number of ratings; `ui/src/settings/SettingsPage.vue` removed
- [x] T009 [US2] `ui/src/taste/RatingsPage.vue` at `/taste/ratings`, kept while one rating is open (`ui/src/App.vue`)
- [x] T010 [US2] `RatingPage.vue` and `CheckPage.vue` lead back to the ratings and to the taste; `DescriptionForm.vue` gives up its draft when it goes
- [x] T011 [US2] `Interface/US5_TasteTests.cs`: the taste, the page of the ratings and the way back

## Phase 3: Every other test follows the new addresses

- [x] T012 Browser tests that opened `/settings` for the description, the ratings or the install steps open their group or the page of the ratings:
  `Adding/US4_SettingsTests.cs`, `Interface/` (`EveryStateTest`, `EverythingInEveryLayoutTests`, `FrameTests`, `US3_ConnectionTests`,
  `US3_PlaceTests`, `US3_WordsTests`, `US4_GetInTests`, `US5_CheckTests`, `US6_AccessibilityTests`, `US6_KeyboardTests`, `US6_ScreenReaderTests`,
  `VersionTests`), `Player/US6_WatchedTests.cs`, `Search/US4_ComeBackTests.cs`
- [x] T013 `InterfaceTest.OpenSettingsGroupAsync`: the way to a group from the bar, on a phone and elsewhere

## Phase 4: Documents

- [x] T014 [US3] [contracts/settings.md](./contracts/settings.md): how a group and a setting are added, the three kinds of setting, and where each
  planned one goes
- [x] T015 Notes in [spec 004's ui.md](../004-interface-rearchitecture/contracts/ui.md) and the [backlog](../../docs/backlog.md)
- [x] T016 All checks pass on the pull request (formatting, types, tests, browsers in three engines, image)
- [x] T017 The owner tries it (SC-002) and says yes; then merge (#47, 2027-01-01)

## Phase 5: Second round, after the owner tried it (2027-01-02)

- [x] T018 `groups.ts`: System, Ratings (kept) and Integrations; `SystemSettings.vue`, `RatingsSettings.vue`, `IntegrationsSettings.vue`,
  `AddingVideos.vue` as a part of Integrations; `pages.ts` for the kept group; `/taste/ratings` leads to `/settings/ratings`
- [x] T019 `SettingsFrame.vue`, `SettingsList.vue`, `GroupPage.vue`: tabs above the group on larger screens; room for the scroll bar (FR-011)
- [x] T020 The settings stay while another page is open (`App.vue`); titles and the move to the first group only while they are open; the draft
  given up when they are left (`DescriptionForm.vue`)
- [x] T021 `ui/tests/settings.test.ts`, `ShellTests.cs` and the browser tests of Phase 3 follow the new groups; `US1_GroupsTests.cs` tests the
  tabs, that nothing moves sideways, and the old address of the ratings
- [x] T022 [contracts/ui.md](./contracts/ui.md), [contracts/settings.md](./contracts/settings.md), the spec, and `docs/deployment.md`
- [ ] T023 All checks pass on the pull request
- [ ] T024 The owner tries it and says yes; then merge

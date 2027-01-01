# Implementation Plan: Settings That Are Easy to Find and Easy to Grow

**Branch**: `010-settings-redesign` | **Date**: 2027-01-01 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/010-settings-redesign/spec.md`

## Summary

The one long settings page becomes groups. One list of groups in the interface decides the addresses, the list that is shown, the headings and the
titles, so a new group is a component and one entry. On a phone the settings start with the list; on larger screens the list stays beside the open
group. The ratings move to a page of their own, `/taste/ratings`, and the taste only counts them.

How later settings are added, and where their values live, is a contract of its own ([contracts/settings.md](./contracts/settings.md)), so that the
planned ones (theme, models, prompts, tags, import, export, backups, archived videos) follow one pattern. None of them is built here.

## Technical Context

**Language/Version**: TypeScript 5.9 and Vue 3.5; C# 14 / .NET 10 for one line of the server

**Primary Dependencies**: no new ones

**Storage**: nothing new, no migration

**Testing**: Vitest for the list of groups; Playwright for .NET in three engines for the pages; xUnit for the server's addresses

**Target Platform**: as before: one container, and current browsers from 320 px wide

**Project Type**: Web application: JSON API and single-page app in one deployable

**Performance Goals**: none beyond today's. The taste reads the first page of the ratings for their number, as the settings did

**Constraints**: addresses of groups never change once released (FR-010). Nothing of a planned setting is shown before it works (FR-009)

**Scale/Scope**: two groups today, about seven once the planned settings exist

**LLM tasks**: none, and none are changed

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-checked after Phase 1 design.*

| Principle | Status | How the plan complies |
|---|---|---|
| I. Spec-Driven Development | ✅ | Spec, plan and tasks are on the branch before the code. The choices made for the owner are listed under "Assumptions" in the spec |
| II. Simplicity & YAGNI (Single User) | ✅ | No package, table, API, store or form generator. The list of groups is a plain array. Each kind of storage in the contract is built with the first setting that needs it |
| III. Provider-Agnostic LLM Access | ✅ | No model is used. The contract keeps providers and models configurable, and says how they may later be shown |
| IV. Faithful Gists | ✅ | Gists are not touched |
| V. Tested Core, Faked Models | ✅ | Each acceptance scenario has a named test ([quickstart §2](./quickstart.md)). The list of groups has unit tests |
| VI. Owner's Data, Owner's Secrets | ✅ | Nothing new is stored, and the ratings stay visible, correctable, resettable and exportable (the export stays on the taste). The contract keeps project secrets in files, lets runtime secrets come from the settings encrypted and write-only, and keeps both out of every answer, log and export |
| Tech constraints: mobile-first | ✅ | The phone gets a list of groups and short pages; the larger layouts add the column beside. Tested at 320, 360, 820 and 1440 px |
| Tech constraints: long work does not block | ✅ | Nothing long |
| Tech constraints: works over HTTP and behind any proxy | ✅ | Two more addresses answered with the page, nothing else |
| Tech constraints: LLM plans state tasks, no cost estimates | ✅ | None are used |

**Post-design re-check**: passes.

## Project Structure

### Documentation (this feature)

```text
specs/010-settings-redesign/
├── spec.md
├── plan.md
├── research.md
├── quickstart.md
├── tasks.md
├── contracts/
│   ├── ui.md          # the addresses and pages
│   └── settings.md    # how a group and a setting are added, and where values live
└── checklists/
    └── requirements.md
```

### Source Code (repository root)

```text
ui/src/settings/
├── groups.ts            # NEW: the list of groups, from which everything else follows
├── SettingsFrame.vue    # NEW: /settings and below; the list beside the group on larger screens
├── SettingsHome.vue     # NEW: /settings on a phone, the list of groups
├── SettingsList.vue     # NEW: the list itself, in both forms, with the version at its end
├── GroupPage.vue        # NEW: /settings/{group}
├── TasteSettings.vue    # NEW: the taste, from the old page, with the number of ratings
├── AddingVideos.vue     # changed: a group, its parts with headings of level 2
└── SettingsPage.vue     # removed
ui/src/taste/
├── RatingsPage.vue      # NEW: /taste/ratings
├── RatingPage.vue       # back to the ratings
├── CheckPage.vue        # back to the taste
└── DescriptionForm.vue  # gives up its draft when it goes, not only when it is kept aside
ui/src/routes.ts, ui/src/App.vue, ui/src/layout/announce.ts
src/Winnow.Web/Shell.cs  # /settings/{group} and /taste/ratings are pages
ui/tests/settings.test.ts
tests/Winnow.E2E.Tests/  # the pages' tests follow the new addresses; Interface/SettingsTests.cs is new
tests/Winnow.Web.Tests/ShellTests.cs
```

**Structure Decision**: as in specs 004 to 009.

## Complexity Tracking

None.

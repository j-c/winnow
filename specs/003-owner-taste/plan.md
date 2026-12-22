# Implementation Plan: The Owner's Taste

**Branch**: `003-owner-taste` | **Date**: 2026-12-22 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/003-owner-taste/spec.md`

## Summary

The owner rates suggestions, and later verdicts follow those ratings and a taste description that the owner can edit. The gist step stops
giving a verdict. It lists what watching adds beyond the gist instead, as substance or filler. A small second model call reads the finished
gist, the taste description and short lines about up to 30 ratings, and gives the verdict. Verdicts are stored apart from the gist, so they can
be made again without touching it. A taste page shows, exports and resets everything that was learned, and a check replays the rated gists to
show whether it helps.

The two open risks of the spec were tested first ([research.md](./research.md)). With a revised default description, 31 of 35 verdicts on
the public samples were as expected (today: 28), and ten ratings were enough to follow three invented owners on 8 to 10 of 10 unrated videos.

## Technical Context

**Language/Version**: C# 14 / .NET 10, as in spec 001

**Primary Dependencies**: none new. ASP.NET Core (Razor Pages, Razor components, Minimal APIs), EF Core 10 (SQLite and Npgsql),
Microsoft.Extensions.AI, htmx with its SSE extension

**Storage**: the existing database. Six new tables and some changed columns, with one migration for each provider and delivered step
([data-model.md](./data-model.md#migrations))

**Testing**: xUnit v3, WebApplicationFactory, Playwright at 360 px, fakes for the model. On demand: `evals/Winnow.Evals` with the public samples
and the invented owners in `taste-samples.json`

**Target Platform**: Linux container on Docker Swarm, one replica

**Project Type**: Web application (server-rendered UI and JSON API in one deployable)

**Performance Goals**: gist with verdict within 3 minutes for videos up to 60 minutes (SC-006); a new verdict within 30 seconds (SC-007).
Measured: gist step 22 s (median) and 33 s (longest), today 17 s and 25 s; verdict about 3 s

**Constraints**: at most 1.5 times today's tokens with 30 ratings, an output token counted as five (SC-011; measured 1.5, so there is no slack);
the taste never reaches the gist step; no taste data in logs; works without JavaScript; usable at 360 px

**Scale/Scope**: one owner; hundreds to low thousands of items; tens to hundreds of ratings; at most 30 of them in a verdict

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-checked after Phase 1 design.*

| Principle | Status | How the plan complies |
|---|---|---|
| I. Spec-Driven Development | ✅ | Spec clarified; SC-011 and the evidence were corrected in the spec before this plan. Plan → tasks → implement. |
| II. Simplicity & YAGNI (Single User) | ✅ | One taste, no record of who rated. No new service, dependency or queue: redone verdicts use the item table and the existing workers. One new background runner for the check (Complexity Tracking). No column for the kind of content until there is a second kind. |
| III. Provider-Agnostic LLM Access | ✅ | Everything goes through `ILlmClient`. New configurable tasks `verdict` and `additions`, both falling back to `gist`. Every call is recorded with its tokens. Token targets only, no prices. |
| IV. Faithful Gists | ✅ | The gist step never sees the taste, and the verdict step never sees the captions and cannot write to the gist. Additions go through the same timestamp check as key points. Partial gists stay marked, and the verdict is told what is missing. |
| V. Tested Core, Faked Models | ✅ | Each acceptance scenario gets a named test ([quickstart §1](./quickstart.md)). Prompt changes are checked with the evaluation program. |
| VI. Owner's Data, Owner's Secrets | ✅ with an exception | The finished feature lets the owner see, correct, reset and export ratings and description. The steps before US4 do not have the export and the resets yet (Complexity Tracking). None of it is logged. It is sent only to the provider of the `verdict` task. Test owners, ratings and videos are invented; the samples are public Creative Commons videos chosen for their characteristics. |
| Tech constraints: mobile-first | ✅ | Playwright at 360 px for rating, the additions list, the taste page and the check. |
| Tech constraints: long work does not block | ✅ | Redone verdicts and checks run in the background with visible state. |
| Tech constraints: LLM plans state tasks, no cost estimates | ✅ | Tasks `gist`, `section-summary`, `verdict`, `additions`. Measured tokens, no cost estimates. |

**Post-design re-check**: still passes. No new dependencies or services. General library export stays on the backlog; new data is stored in plain
columns and JSON, so it stays exportable, and the taste has its own export.

## Design in short

**A new item**: captions → gist with additions, checked and stored → verdict from gist, taste and ratings → done. If the verdict fails, the item is
done without a suggestion. A temporary provider error is tried twice more first. An item interrupted after its gist was stored goes on with the
verdict.

**Watched**: a small script reports when a link to the video is opened, and the item is marked. The link itself stays a plain link to YouTube
(research R15). The mark never makes a rating.

**Suggest again**: the item is marked `Pending` and a worker is woken. The worker first writes the additions if the gist has none, then the
verdict. The open page gets the result over the event stream.

**A check**: one runner takes the rated items in turn. For each: write missing additions, judge with the default description and no ratings,
judge with the current description and the other ratings, store one result row.

**One place for each rule** (all in `Winnow.Core`, without I/O, so they are easy to test):

| Class | Responsibility |
|---|---|
| `FaithfulnessChecker` | Extended: additions are snapped to captions or dropped |
| `TimeShares` | Shares of key points, substance and filler (research R2) |
| `RatingSelector` | Which ratings, in which order (FR-019, FR-020) |
| `VerdictPrompt` | Builds the input, including the 190-character rating lines (research R4) |
| `VerdictMaker` | Calls the `verdict` task and checks the marks and the close call |
| `AdditionsWriter` | Calls the `additions` task for older gists |
| `SuggestionService` | Ties these together. The item processor, a redo and the check all use it |

## Project Structure

### Documentation (this feature)

```text
specs/003-owner-taste/
├── spec.md
├── plan.md              # this file
├── research.md          # Phase 0: tests and decisions
├── data-model.md        # Phase 1
├── quickstart.md        # Phase 1
├── contracts/
│   ├── prompts.md
│   ├── verdict-output.schema.json
│   ├── additions-output.schema.json
│   ├── api.md
│   ├── ui-routes.md
│   ├── configuration.md
│   └── taste-export.md
├── checklists/requirements.md
└── tasks.md             # Phase 2 (/speckit-tasks)
```

### Source Code (repository root)

```text
src/
├── Winnow.Core/
│   ├── Gists/                   # changed: Gist (+ additions, − verdict), GistPipeline, GistOutput, FaithfulnessChecker, Prompts/
│   │   ├── Addition.cs, TimeShares.cs, AdditionsWriter.cs
│   │   └── Prompts/             # + verdict.system.txt, taste-default.txt, additions.system.txt
│   ├── Taste/                   # new: Suggestion, Rating, TasteDescription, RatingSelector, VerdictPrompt, VerdictMaker,
│   │                            #      SuggestionService, RatingService, TasteCheck, TasteExport
│   ├── Items/                   # changed: Item (suggestion state, removal), ItemProcessor, DeleteService, SubmissionService
│   └── Abstractions/            # + ITasteRepository; changed: IItemRepository, IItemQueue
├── Winnow.Infrastructure/
│   ├── Persistence/             # changed: context, repositories, queue; + TasteRepository; migrations for both providers
│   ├── Processing/              # changed: ProcessingWorker; + TasteCheckRunner
│   ├── Llm/LlmTaskResolver.cs   # changed: fallback for verdict and additions
│   └── Configuration/           # changed: RatingLimit, new default for MaxOutputTokens
└── Winnow.Web/
    ├── Api/                     # changed: ItemsEndpoints, Dtos, DtoMapper; + TasteEndpoints
    ├── Components/              # changed: GistView, ItemRow; + RatingView, AdditionsView
    ├── Pages/Taste/             # new: Index, Rating, Check, confirmations
    ├── Pages/Items/             # changed: Delete; + Rating, Watched, Suggestion
    ├── wwwroot/js/opened.js     # new: reports an opened video
    └── Events/                  # changed: the stream stays open while a suggestion is pending
tests/                           # the same projects; new tests beside the code they cover
evals/Winnow.Evals/
├── samples.json                 # two samples added
├── taste-samples.json           # new: 40 invented gists and three invented owners
└── Program.cs                   # + repeated runs, token factor, taste mode
```

**Structure Decision**: The existing three projects. Taste gets its own folder in the core because it depends on gists and items and neither may
depend on it, apart from `ItemProcessor` calling `SuggestionService`.

## Order of work

1. **Gist with additions and a separate verdict** using the default description, with the migration and the evaluation program. Everything else
   needs it, and it carries the prompt risk. It has to reach SC-003 and SC-010 before the rest starts. "Suggest again" is part of it, with the
   lists for older gists, because a failed verdict must be repeatable from the start (FR-016).
2. **Rating** (US1), **showing additions** (US2): both useful alone. Ratings can be collected from here on.
3. **Verdicts that follow the taste** (US3): ratings and description in the prompt, and what a suggestion was based on.
4. **Taste page, export, resets** (US4), then **the check** (US5).

## Risks

| Risk | What the plan does about it |
|---|---|
| Tokens are at the limit of SC-011 | Fixed line length for ratings; the evaluation program reports the factor on every run. For now it is information and does not stop the work |
| Default description fits the seven samples too closely | It was tried on invented videos and newly made gists. The owner's check is the real test |
| Another model reacts differently to the prompts | `verdict` has its own model setting. The evaluation program runs against any configured model before a switch |
| Deployments with a low `MaxOutputTokens` cut gists off | New default of 4,000; release notes |
| The query filter hides removed items where they are needed, or shows them where they are not | One repository for reading removed items, and tests for library, search by video, API and events |

## Complexity Tracking

| Item | Why needed | Simpler alternative rejected because |
|---|---|---|
| **Exception to Principle VI**: US1 to US3 can be merged before the export and the resets of US4 exist | The owner wants to start collecting ratings early, and approved this for this spec only (2026-12-22). Single ratings can be seen, corrected and removed from US1 on. The feature is finished only when US4 is in and the Constitution Check passes without the exception (T105) | Publishing nothing before US4 delays the ratings that everything else needs |
| A second model call for each gist | The taste must not reach the step that writes the gist (Principle IV), and a verdict must be repeatable without a new gist | One call mixes both; measured in research R1 |
| A second background service, `TasteCheckRunner` | A check of 30 ratings is 60 calls and must not hold up submissions (FR-033) | In the item workers it would take one of two workers away for minutes |
| Removed items stay as hidden rows | FR-008 keeps nearly all of a rated item (research R9) | A copy in another shape needs its own code for reading, checking and exporting |
| Suggestions as a history and not one row | A rating has to keep the suggestion it answered, also when that is replaced meanwhile (research R8) | One row loses it |

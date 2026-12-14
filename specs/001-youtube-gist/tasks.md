---

description: "Task list for 001-youtube-gist"
---

# Tasks: YouTube Gist

**Input**: Design documents from `/specs/001-youtube-gist/`

**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md),
[data-model.md](./data-model.md), [contracts/](./contracts/), [quickstart.md](./quickstart.md)

**Tests**: REQUIRED. Constitution Principle V says all production code is covered by
tests, and every acceptance criterion maps to an automated test. Within each phase,
test tasks come first and MUST fail before implementation begins. Acceptance tests are
named `US{n}_S{m}_{Description}` after the spec scenario they prove.

**Organization**: Tasks are grouped by user story, in priority order: US1 (P1), US5 (P1),
US2 (P2), US3 (P2), US4 (P3).

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependency on unfinished tasks)
- **[Story]**: The user story the task belongs to (US1–US5)
- Field constraints are cited as `data-model.md Entity.Field` and are not restated

## Path Conventions

From [plan.md](./plan.md#project-structure): `src/Winnow.Core`, `src/Winnow.Infrastructure`,
`src/Winnow.Web`, `tests/Winnow.*.Tests`, `tests/Winnow.TestSupport` (shared fakes and
hosts), `tests/Fixtures`, `deploy/`, `evals/`.


## Status (updated 2026-12-13)

**Done.** Phases 1–8 are implemented and tested. The live provider is Azure model inference (Microsoft Foundry), reached by
configuration only (T121). The `anthropic` adapter
was validated live on Amazon Bedrock (T119). Open by the owner's decision: the full 10-gist review of SC-004 (a few were read, no
problems found). What was validated and what was not is in
[checklists/validation.md](./checklists/validation.md).

**Environment needed to run everything.**
- .NET 10 SDK (`global.json` pins 10.0.100). If the host has only an older SDK, install one to `~/.dotnet` with Microsoft's install
  script and put it on `PATH` with `DOTNET_ROOT`.
- `dotnet tool restore` for `dotnet-ef` and `reportgenerator`. Migrations: `dotnet ef migrations add <Name> --context <SqliteWinnowDbContext|PostgresWinnowDbContext> --project src/Winnow.Infrastructure --startup-project src/Winnow.Web --output-dir Persistence/<Sqlite|Postgres>/Migrations --namespace Winnow.Infrastructure.Persistence.<Sqlite|Postgres>.Migrations`.
- PostgreSQL for the PostgreSQL persistence run: `WINNOW_TEST_POSTGRES="Host=...;Database=...;Username=...;Password=..."`. A throwaway container works: `docker run -d -e POSTGRES_PASSWORD=pw -e POSTGRES_DB=winnow_test -p 55432:5432 postgres:17-alpine`.
- Playwright's Chromium for the browser tests (see T041); they skip when it is missing, and they run one class at a time (`xunit.runner.json`).
- `dotnet test` uses Microsoft Testing Platform: `dotnet test --solution Winnow.sln` or `--project <csproj>`; projects without tests exit with code 8 (`--ignore-exit-code 8`).
- The sandbox network is allowlist-only: ask the user to allow any blocked host.

**Decisions made in code (differences from the plan).**
1. `TimeProvider` is used everywhere instead of an `IClock` port; tests use `FakeTimeProvider`.
2. Provider selection is lazy (resolved from `DatabaseOptions` when the factory is first requested).
3. `Item.Claim` also takes over an in-progress item whose lease has expired; startup recovery requeues everything left in progress by a previous run (single instance).
4. The "too little speech" rule is in `ItemProcessor` (`Winnow:MinimumSpokenWords`, default 20, sound tags ignored).
5. Real YouTube data showed things the track selector must handle (see `tests/Fixtures/README.md`).
6. Auth mode, session key and network settings are read once in `Program.cs` before the host is built, because they decide which services and middleware exist. The test factory therefore also passes its settings as environment variables while the host is built.
7. The home page connects to `/events?view=rows`, which sends compact library rows under the same `item-{id}` event names; the item page keeps the full fragment.
8. LLM adapters keep `Microsoft.Extensions.AI` and the Anthropic SDK (research R3).

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Solution skeleton, build rules and fixtures.

- [X] T001 Create `Winnow.sln` with projects `src/Winnow.Core`, `src/Winnow.Infrastructure`, `src/Winnow.Web` (ASP.NET Core), `tests/Winnow.Core.Tests`, `tests/Winnow.Infrastructure.Tests`, `tests/Winnow.Web.Tests`, `tests/Winnow.E2E.Tests`, `tests/Winnow.TestSupport`. References: Infrastructure→Core, Web→Core+Infrastructure; `Winnow.Core` references no EF Core, HTTP or provider packages
- [X] T002 Create `Directory.Build.props` (net10.0, nullable enabled, `TreatWarningsAsErrors`, .NET analyzers, implicit usings) and `Directory.Packages.props` with central versions for the packages in research R3, R7, R10, R12 and R13 (EF Core SQLite + Npgsql, Microsoft.Extensions.AI + OpenAI, the Anthropic SDK, KeyPerFile, xUnit v3, Mvc.Testing, WireMock.Net, Microsoft.Playwright, coverlet, Testcontainers.PostgreSql); **Verify** the current Anthropic .NET SDK package (research R3) — *Anthropic/OpenAI/Microsoft.Extensions.AI packages deliberately not added yet; see Handoff notes, open decision 1. Test runner is xunit.v3 on Microsoft Testing Platform (opted in via global.json), so Microsoft.Testing.Extensions.CodeCoverage replaces coverlet.collector*
- [X] T003 [P] Add `.editorconfig` (C# style rules enforced at build), a .NET `.gitignore` (bin/obj, `*.db*`, `.env*`, local data dirs) and `.dockerignore` at the repo root, and confirm `dotnet format --verify-no-changes` passes on the empty solution (constitution: linting/formatting gate)
- [X] T004 [P] Add `coverlet.runsettings` and a test-project `Directory.Build.props` in `tests/` that fail the build below a 90% line-coverage floor on `src/` assemblies, and generate an HTML/Cobertura report listing uncovered lines (research R13) — *`scripts/coverage.sh` runs each test project with its own report, merges them, and fails below the floor (script, not build); first run 92%*
- [X] T005 [P] Write architecture tests asserting `Winnow.Core` has no reference to EF Core, ASP.NET Core, Microsoft.Extensions.AI or any provider SDK, and that `Winnow.Web` never uses provider SDK types directly, in `tests/Winnow.Core.Tests/ArchitectureTests.cs` (Principle III)
- [X] T006 [P] Record fixtures from public videos with `yt-dlp --dump-single-json --skip-download` plus `json3` tracks: human captions, auto-only captions, no captions, non-English captions, a 2-hour+ video, a sub-1-minute Short, a private/removed video error, and an upcoming premiere error. Store them in `tests/Fixtures/youtube/`, with `tests/Fixtures/README.md` explaining how to re-record (network is used only when recording, never in tests) — *real fixtures recorded 2026-11-23 with yt-dlp 2026.10.26 by tests/Fixtures/RecordYouTubeFixtures.cs; error fixtures other than the missing-video one are hand-written, see tests/Fixtures/README.md*

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Domain model, persistence (both providers), configuration, host and test
support that every story uses.

**⚠️ CRITICAL**: No user story work begins until this phase is complete.

### Tests (write first)

- [X] T007 [P] Unit tests for YouTube URL parsing: watch, `youtu.be`, `m.`, Shorts, embed, extra params (`t`, `list`, tracking) → same ID; non-YouTube, channel, playlist-only and malformed URLs rejected (FR-002, FR-003; `data-model.md Item.VideoId`) in `tests/Winnow.Core.Tests/Items/YouTubeVideoIdTests.cs`
- [X] T008 [P] Unit tests for item state transitions and failure codes: every allowed and forbidden transition in the data-model diagram; retry only from `Failed`; failure fields set only when `Failed` (`data-model.md Item.Status`, `Item.FailureCode`, `Item.FailureMessage`, `Item.Retryable`, `Item.Attempts`) in `tests/Winnow.Core.Tests/Items/ItemStateTests.cs`
- [X] T009 [P] Unit tests for transcript validation (`data-model.md Transcript.Segments`, `Transcript.Kind`, `Transcript.Language`, `Transcript.CharacterCount`) in `tests/Winnow.Core.Tests/Transcripts/TranscriptTests.cs`
- [X] T010 [P] Unit tests for gist invariants: Partial ⇔ ranges present; Skim ⇔ at least one worth-jumping key point; key point count rules; ordering by start (`data-model.md Gist.Completeness`, `Gist.UncoveredRanges`, `Gist.Verdict`, `Gist.Tldr`, `KeyPoint.Ordinal`, `KeyPoint.StartSeconds`, `KeyPoint.WorthJumpingTo`) in `tests/Winnow.Core.Tests/Gists/GistInvariantTests.cs`
- [X] T011 [P] Persistence test suite as an abstract base with providers: SQLite `wal`, SQLite `delete`, and PostgreSQL when `WINNOW_TEST_POSTGRES` is set (`Category=Persistence`). Cover: round-trip of every entity; unique `data-model.md Item.VideoId`; cascade delete of Transcript/Gist/KeyPoint; `data-model.md LlmCallRecord.ItemId` set to null on item delete; newest-first ordering by `Item.Id`; JSON columns (`Transcript.Segments`, `Gist.UncoveredRanges`); `LlmCallRecord.ReportedCost` decimal precision. In `tests/Winnow.Infrastructure.Tests/Persistence/PersistenceTests.cs` — *suite passes on SQLite wal and delete; the PostgreSQL run is skipped here because it needs WINNOW_TEST_POSTGRES and no server was available*
- [X] T012 [P] Configuration tests: values from a temp KeyPerFile directory override env and appsettings; invalid or missing `Database`/`Llm`/`YouTube` settings fail startup with a message naming the key; secret values never appear in captured logs or in `ToString()` of options (FR-034, research R12) in `tests/Winnow.Web.Tests/Configuration/ConfigurationTests.cs`
- [X] T013 [P] Health check tests: `GET /healthz` returns 200 `{"status":"healthy"}` with no other data, and 503 when the database is unavailable (FR-036) in `tests/Winnow.Web.Tests/Api/HealthTests.cs`

### Implementation

- [X] T014 [P] Implement the URL parser and `VideoId` value type (`data-model.md Item.VideoId`) in `src/Winnow.Core/Items/YouTubeVideoId.cs`
- [X] T015 [P] Implement `Item`, `ItemStatus`, `FailureCode` and transition methods in `src/Winnow.Core/Items/Item.cs`, `ItemStatus.cs`, `FailureCode.cs`, per `data-model.md` fields `Item.Id`, `Item.VideoId`, `Item.SubmittedUrl`, `Item.Status`, `Item.FailureCode`, `Item.FailureMessage`, `Item.Retryable`, `Item.Attempts`, `Item.NextAttemptAt`, `Item.LeaseOwner`, `Item.LeaseExpiresAt`, `Item.CreatedAt`, `Item.UpdatedAt`, `Item.CompletedAt`, `Item.Title`, `Item.ChannelName`, `Item.ChannelUrl`, `Item.DurationSeconds`, `Item.ThumbnailUrl`, `Item.PublishedAt`, and the data-model state-transition diagram and failure-code table
- [X] T016 [P] Implement `Transcript` and `TranscriptSegment` with validation in `src/Winnow.Core/Transcripts/Transcript.cs`, per `data-model.md` fields `Transcript.ItemId`, `Transcript.Language`, `Transcript.Kind`, `Transcript.Segments`, `Transcript.CharacterCount`
- [X] T017 [P] Implement `Gist`, `KeyPoint`, `Verdict`, `Completeness` and `TimeRange` with invariants, plus the derived video link and transcript anchor, in `src/Winnow.Core/Gists/Gist.cs`, `KeyPoint.cs`, per `data-model.md` fields `Gist.ItemId`, `Gist.Language`, `Gist.Tldr`, `Gist.Verdict`, `Gist.VerdictReason`, `Gist.Audience`, `Gist.Completeness`, `Gist.UncoveredRanges`, `Gist.Provider`, `Gist.Model`, `Gist.CreatedAt`, `KeyPoint.GistItemId`, `KeyPoint.Ordinal`, `KeyPoint.Text`, `KeyPoint.StartSeconds`, `KeyPoint.Quote`, `KeyPoint.WorthJumpingTo`
- [X] T018 [P] Implement the LLM port types `ILlmClient`, `LlmRequest`, `LlmResult<T>`, `LlmError` and `LlmCallRecord` per [contracts/llm-port.md](./contracts/llm-port.md) in `src/Winnow.Core/Llm/`, with `LlmCallRecord` per `data-model.md` fields `LlmCallRecord.Id`, `LlmCallRecord.ItemId`, `LlmCallRecord.Task`, `LlmCallRecord.Provider`, `LlmCallRecord.Model`, `LlmCallRecord.InputTokens`, `LlmCallRecord.OutputTokens`, `LlmCallRecord.TotalTokens`, `LlmCallRecord.LatencyMs`, `LlmCallRecord.Outcome`, `LlmCallRecord.ErrorCode`, `LlmCallRecord.ReportedCost`, `LlmCallRecord.ReportedCostCurrency`, `LlmCallRecord.CreatedAt` — *LlmRequest carries ItemId; ILlmTaskCatalog added alongside for sectioning limits*
- [X] T019 [P] Define ports `ICaptionSource` (returns video details + transcript, or a failure code), `IItemRepository`, `ILlmCallRecorder`, `IItemEvents` (publish/subscribe item changes, research R6), `IProcessingSignal`, `IClock` and `IIdGenerator` (ULID) in `src/Winnow.Core/Abstractions/` — *TimeProvider replaces IClock; IItemQueue, IDatabaseHealth and ILlmTaskCatalog were added*
- [X] T020 Implement `WinnowDbContext` and entity configurations: ULID `char(26)`, JSON columns, unique index on `Item.VideoId`, cascades and set-null per `data-model.md` (`Transcript.ItemId`, `Gist.ItemId`, `KeyPoint.GistItemId`, `LlmCallRecord.ItemId`) in `src/Winnow.Infrastructure/Persistence/WinnowDbContext.cs` and `Persistence/Configurations/`
- [X] T021 [P] Implement `SqliteWinnowDbContext` (TEXT JSON, journal mode from `Database:SqliteJournalMode`) and generate its initial migration in `src/Winnow.Infrastructure/Persistence/Sqlite/`
- [X] T022 [P] Implement `PostgresWinnowDbContext` (`jsonb`) and generate its initial migration in `src/Winnow.Infrastructure/Persistence/Postgres/` — *migration generated but not yet run against a real PostgreSQL server*
- [X] T023 Implement provider selection from `Database:Provider`, the connection string secret for `postgres`, and automatic migration at startup, in `src/Winnow.Infrastructure/Persistence/PersistenceServiceCollectionExtensions.cs` ([contracts/configuration.md](./contracts/configuration.md#database-fr-037a-research-r7)) — *provider selection is lazy (resolved from `DatabaseOptions` on first use); exercised through the app host in the Web tests*
- [X] T024 Implement `ItemRepository` (add, get by id, get by `VideoId`, newest-first page by `Item.Id` cursor, delete, save gist/transcript) and `LlmCallRecorder` (persist + structured log event, no content or keys) in `src/Winnow.Infrastructure/Persistence/ItemRepository.cs` and `LlmCallRecorder.cs`
- [X] T025 Implement the composition root: config layering (appsettings → env → optional KeyPerFile `/run/secrets`), options classes with `ValidateOnStart` for `Winnow`, `Database`, `Llm`, `YouTube`, redacting `ToString()` on secret-bearing options, and JSON console logging, in `src/Winnow.Web/Program.cs` and `src/Winnow.Web/Configuration/` — *secret files are layered last via `Winnow:SecretsDirectory` (default `/run/secrets`); `LlmOptions` and `YouTubeOptions` live in `src/Winnow.Infrastructure/Configuration/`; auth options come with US5*
- [X] T026 [P] Implement `/healthz` with a database check in `src/Winnow.Web/Api/HealthEndpoints.cs`
- [X] T027 [P] Implement Problem Details with a stable `code` extension and the codes in [contracts/openapi.yaml](./contracts/openapi.yaml) (`Problem.code`) in `src/Winnow.Web/Api/Problems.cs`
- [X] T028 [P] Create the mobile-first base layout: CSS custom-property tokens, light/dark via `prefers-color-scheme`, 44 px touch targets, 360 px baseline, vendored `htmx.min.js` and the htmx SSE extension (pinned versions, no CDN) in `src/Winnow.Web/Pages/Shared/_Layout.cshtml`, `src/Winnow.Web/wwwroot/css/site.css`, `src/Winnow.Web/wwwroot/lib/htmx/` — *htmx 2.0.11 and htmx-ext-sse 2.2.4 vendored, tarball integrity checked against npm; layout and CSS have no page using them until US1*
- [X] T029 Create test support: `WinnowAppFactory` (temp SQLite per test, settable clock, config overrides, log capture), `FakeLlmClient` (scripted results/errors, records requests), `FakeCaptionSource` (serves `tests/Fixtures/youtube`), and a Kestrel-hosted variant for Playwright, in `tests/Winnow.TestSupport/`

**Checkpoint**: Foundation ready. `dotnet test` passes for Phase 2 tests.

---

## Phase 3: User Story 1 - Get the gist of a YouTube video (Priority: P1) 🎯 MVP

**Goal**: Paste a captioned video URL and get a faithful gist (TL;DR, timestamped key
points, advisory verdict, audience) with a viewable transcript.

**Independent Test**: Submit a captioned public video and confirm the gist, timestamp links
and transcript view (spec US1).

### Tests for User Story 1 (write first) ⚠️

- [X] T030 [P] [US1] Caption track selection tests: human preferred over auto, original language over translations, translated tracks never used (FR-010; `data-model.md Transcript.Kind`, `Transcript.Language`) in `tests/Winnow.Core.Tests/Transcripts/CaptionTrackSelectorTests.cs`
- [X] T031 [P] [US1] `json3` parser tests against fixtures: segment times, cleaned text, no rolling duplicates in auto captions, `CharacterCount` (`data-model.md Transcript.Segments`, `Transcript.CharacterCount`); skips events without text and newline-only append events, merges word-level segs, collapses embedded newlines, sorts by start in `tests/Winnow.Infrastructure.Tests/YouTube/Json3CaptionParserTests.cs`
- [X] T032 [P] [US1] `yt-dlp` adapter tests using a fake executable script that replays fixtures: details mapped to `data-model.md Item.Title`, `Item.ChannelName`, `Item.ChannelUrl`, `Item.DurationSeconds`, `Item.ThumbnailUrl`, `Item.PublishedAt`; errors mapped to `video_unavailable`, `not_yet_available`, `no_captions`, `youtube_blocked`; timeout handling; arguments include `--skip-download` in `tests/Winnow.Infrastructure.Tests/YouTube/YtDlpCaptionSourceTests.cs`
- [X] T033 [P] [US1] Sectioning tests: fits → one section; too long → sections on segment boundaries under `InputTokenLimit` with prompt/output headroom using `Llm:CharsPerToken`; no segment lost or duplicated (FR-015, FR-015a) in `tests/Winnow.Core.Tests/Transcripts/TranscriptSectionerTests.cs`
- [X] T034 [P] [US1] Faithfulness tests: timestamps outside `[0, duration)` dropped; snapping to the nearest segment start within `Winnow:TimestampToleranceSeconds`; non-verbatim quotes removed while the key point is kept (normalised whitespace/case/punctuation); Skim targets valid; retry signalled when too few key points remain (FR-013, FR-014; `data-model.md KeyPoint.StartSeconds`, `KeyPoint.Quote`, `KeyPoint.WorthJumpingTo`) in `tests/Winnow.Core.Tests/Gists/FaithfulnessCheckerTests.cs`
- [X] T035 [P] [US1] Gist pipeline tests with `FakeLlmClient`: single call; map-reduce for long transcripts; section failure → `Partial` with exact uncovered ranges; `ContextTooLong` → re-section smaller; `InvalidOutput`/`Unavailable` → failure codes; prompts carry the configured gist language and the caption language; `Gist.Provider`/`Gist.Model` taken from the call record (`data-model.md Gist.Completeness`, `Gist.UncoveredRanges`, `Gist.Language`, `Gist.Provider`, `Gist.Model`) in `tests/Winnow.Core.Tests/Gists/GistPipelineTests.cs`
- [X] T036 [P] [US1] Shared LLM adapter contract suite (abstract) covering every rule in [contracts/llm-port.md](./contracts/llm-port.md), run against WireMock by default and live with `WINNOW_LIVE_LLM=1` (`Category=LiveLlm`), in `tests/Winnow.Infrastructure.Tests/Llm/LlmAdapterContractTests.cs`
- [X] T037 [P] [US1] OpenAI-compatible adapter tests (WireMock): native vs prompt structured output, one repair attempt, error mapping (5xx/429/timeout → Unavailable, context-length → ContextTooLong), tokens recorded only when returned, `ReportedCost` from OpenRouter `usage.cost` and from the LiteLLM cost header, **null when absent** (`data-model.md LlmCallRecord.ReportedCost`, `LlmCallRecord.ReportedCostCurrency`, `LlmCallRecord.InputTokens`, `LlmCallRecord.Outcome`) in `tests/Winnow.Infrastructure.Tests/Llm/OpenAiCompatibleLlmClientTests.cs`
- [X] T038 [P] [US1] Anthropic adapter tests (WireMock): the same contract plus Anthropic-specific error shapes, in `tests/Winnow.Infrastructure.Tests/Llm/AnthropicLlmClientTests.cs`
- [X] T039 [P] [US1] Item processor tests: too little speech (fewer than `Winnow:MinimumSpokenWords` spoken words, ignoring sound tags like [Music]) → `insufficient_speech` with no LLM call; `Queued → FetchingCaptions → Summarising → Done` with transcript and gist saved; a caption failure leads to `Failed` with the right code and no gist; no LLM call when captions fail; only captions and video details are sent to the LLM (FR-020) in `tests/Winnow.Core.Tests/Items/ItemProcessorTests.cs`
- [X] T040 [P] [US1] Acceptance tests US1_S1–US1_S6 via the web UI with fakes: submit → gist delivered on the `/events` stream after processing; timestamp links `&t={s}s`; video details shown; transcript view with anchors and key-point links; all URL forms recognised; resubmitting the same video returns the existing item rather than an error; auto-caption and other-language notes; verdict rendered after the TL;DR and key points (FR-012b); partial note shown, in `tests/Winnow.Web.Tests/Stories/US1_GetGistTests.cs`
- [X] T041 [P] [US1] Playwright test at 360×740: paste URL → status changes and the gist appear without reload and with no timer-driven requests (network log shows only the SSE stream), timestamp link target correct, transcript expands, no horizontal scroll (FR-039) in `tests/Winnow.E2E.Tests/US1_MobileGistTests.cs` — *passes in Chromium 159 (headless shell). Install with `node bin/Debug/net10.0/.playwright/package/cli.js install --with-deps chromium` (needs `libatomic1`); set `PLAYWRIGHT_BROWSERS_PATH` if not using the default cache. The tests skip when no browser is available.*
- [X] T042 [P] [US1] Event tests: `IItemEvents` delivers every state change after commit, in order per item, to all subscribers; a slow subscriber drops oldest events without blocking publishers; `/events` sends a snapshot of unfinished items on connect, then `item-{id}` fragments per change, a heartbeat comment every `Winnow:EventHeartbeatSeconds`, and `Cache-Control: no-cache` + `X-Accel-Buffering: no` headers, in `tests/Winnow.Infrastructure.Tests/Processing/InProcessItemEventsTests.cs` and `tests/Winnow.Web.Tests/Events/EventsStreamTests.cs`
- [X] T043 [P] [US1] Worker wake-up tests: a submission is claimed immediately after the signal with no fixed polling interval; an idle worker with nothing due waits until the earliest `data-model.md Item.NextAttemptAt` / `Item.LeaseExpiresAt` (fake clock) or a signal, whichever is first; a lost signal is recovered at startup, in `tests/Winnow.Infrastructure.Tests/Processing/WorkerWakeupTests.cs`

### Implementation for User Story 1

- [X] T044 [P] [US1] Implement `CaptionTrackSelector` in `src/Winnow.Core/Transcripts/CaptionTrackSelector.cs`
- [X] T045 [P] [US1] Implement `Json3CaptionParser` in `src/Winnow.Infrastructure/YouTube/Json3CaptionParser.cs`
- [X] T046 [US1] Implement `YtDlpCaptionSource` (process runner with timeout and cancellation, metadata + track download to a temp dir, error classification, `YouTube` options) in `src/Winnow.Infrastructure/YouTube/YtDlpCaptionSource.cs` (`YouTubeOptions` is in `src/Winnow.Infrastructure/Configuration/`)
- [X] T047 [P] [US1] Implement `TranscriptSectioner` in `src/Winnow.Core/Transcripts/TranscriptSectioner.cs`
- [X] T048 [P] [US1] Implement `FaithfulnessChecker` in `src/Winnow.Core/Gists/FaithfulnessChecker.cs`
- [X] T049 [P] [US1] Add the gist output DTO matching [contracts/gist-output.schema.json](./contracts/gist-output.schema.json), a section-summary output schema and DTO, and the system/user prompt templates for `gist` and `section-summary` (gist language, caption language, verdict as advice, audience, verbatim-only quotes) as embedded resources in `src/Winnow.Core/Gists/Prompts/` and `src/Winnow.Core/Gists/GistOutput.cs`
- [X] T050 [US1] Implement `GistPipeline` (single or map-reduce, bounded parallel sections, re-section on `ContextTooLong`, faithfulness pass with one retry, partial handling, assembly into `Gist`) in `src/Winnow.Core/Gists/GistPipeline.cs`
- [X] T051 [P] [US1] Implement LLM options and task resolution (named providers, `gist` and `section-summary` tasks with fallback, `StructuredOutput`, limits, validation) in `src/Winnow.Infrastructure/Configuration/LlmOptions.cs` and `src/Winnow.Infrastructure/Llm/LlmTaskResolver.cs`
- [X] T052 [US1] Implement the shared structured-output client base (schema validation, one repair attempt, error mapping, `LlmCallRecord` creation and `ILlmCallRecorder` call) on `IChatClient` in `src/Winnow.Infrastructure/Llm/StructuredLlmClient.cs`
- [X] T053 [P] [US1] Implement `ReportedCostCapturingHandler` (reads the provider-reported cost from the body or header, never computes one) in `src/Winnow.Infrastructure/Llm/ReportedCostCapturingHandler.cs`
- [X] T054 [US1] Implement the OpenAI-compatible adapter (configurable `BaseUrl`, optional key) in `src/Winnow.Infrastructure/Llm/OpenAiCompatibleLlmClient.cs`
- [X] T055 [US1] Implement the Anthropic adapter in `src/Winnow.Infrastructure/Llm/AnthropicLlmClient.cs`
- [X] T056 [US1] Implement `ItemProcessor` (status updates, caption fetch, pipeline, save transcript/gist, `data-model.md Item.CompletedAt`, failure codes and messages; publish an `IItemEvents` change after each committed transition) in `src/Winnow.Core/Items/ItemProcessor.cs`
- [X] T057 [US1] Implement `SubmissionService.Submit(url)`: parse; if an item with that `data-model.md Item.VideoId` already exists, return it (`duplicate=true`) instead of creating one; otherwise create a `Queued` item, then raise `IProcessingSignal` and publish an `IItemEvents` change. US3 (T101) adds race handling and the UI redirect. In `src/Winnow.Core/Items/SubmissionService.cs`
- [X] T058 [US1] Implement a basic single `ProcessingWorker` `BackgroundService` that waits on `IProcessingSignal` or the earliest due time (no fixed-interval polling), claims the oldest due `Queued` item and runs `ItemProcessor` (extended in US2), in `src/Winnow.Infrastructure/Processing/ProcessingWorker.cs`
- [X] T059 [P] [US1] Implement `InProcessItemEvents` (broadcast, bounded per-subscriber channels, drop-oldest) and `ProcessingSignal` (coalescing wake-up) in `src/Winnow.Infrastructure/Processing/InProcessItemEvents.cs` and `ProcessingSignal.cs`
- [X] T060 [US1] Implement the `GET /events` SSE endpoint: snapshot on connect, `item-{id}` events carrying the rendered `_Status`/`_Gist` fragment, heartbeat, no buffering, cancellation on disconnect, in `src/Winnow.Web/Events/EventsEndpoint.cs` (research R8, [contracts/ui-routes.md](./contracts/ui-routes.md))
- [X] T061 [US1] Build the home page (submit box) and `POST /items` per [contracts/ui-routes.md](./contracts/ui-routes.md) in `src/Winnow.Web/Pages/Index.cshtml(.cs)`
- [X] T062 [US1] Build the item page and partials: status fragment `GET /items/{id}/status` for the initial render and resync; live updates via `hx-ext="sse"` `sse-connect="/events"` / `sse-swap="item-{id}"` (no polling); gist (TL;DR, key points with video and transcript links, verdict below them, audience, completeness, caption kind/language notes); collapsed transcript with segment anchors, in `src/Winnow.Web/Pages/Items/Details.cshtml(.cs)`, `_Status.cshtml`, `_Gist.cshtml`, `_Transcript.cshtml`
- [X] T063 [US1] Register US1 services, adapters (by provider `Type`) and the worker in `src/Winnow.Web/Program.cs` and `src/Winnow.Infrastructure/InfrastructureServiceCollectionExtensions.cs`

**Checkpoint**: US1 works end to end with `Auth:Mode` effectively open; T030–T043 pass.

---

## Phase 4: User Story 5 - Deployer chooses how Winnow is protected (Priority: P1)

**Goal**: `none`/`forms`/`oidc` auth, proxy-aware HTTP, session keys, container and Swarm
stacks.

**Independent Test**: Start in each mode and verify access rules (spec US5).

### Tests for User Story 5 (write first) ⚠️

- [X] T064 [P] [US5] Auth mode validation tests: unset/invalid mode refuses to start (US5_S2); missing `forms`/`oidc` settings refuse to start; `none` logs the warning and everything is open (US5_S1) in `tests/Winnow.Web.Tests/Auth/AuthModeTests.cs`
- [X] T065 [P] [US5] Forms auth tests: redirect to login with `returnUrl` and back (US5_S3); generic error on bad username or password; 6th attempt within 15 minutes throttled (US5_S4); logout (US5_S7); `/api/*` unauthenticated → 401 Problem `unauthenticated`, no redirect (FR-030) — *asserted for every `/api/v1` operation in US4_ApiTests (T108)*; unauthenticated htmx request (`HX-Request`) → 401 with `HX-Redirect` to login carrying `returnUrl`; `/events` without a session → 401; POST without antiforgery token rejected; cookie `HttpOnly`, `SameSite=Lax`, `Secure` only when `PublicBaseUrl` is HTTPS (FR-032); sliding `SessionLifetime`, in `tests/Winnow.Web.Tests/Auth/FormsAuthTests.cs`
- [X] T066 [P] [US5] Build the fake in-process OpenID provider (discovery, authorize, token with PKCE verification, JWKS, configurable claims) in `tests/Winnow.TestSupport/FakeOidcProvider.cs`
- [X] T067 [US5] OIDC tests with the fake provider: allowed `sub` admitted and returned to the original page (US5_S5); a different identity → access denied page, no session cookie (US5_S6); `email` mode requires `email_verified=true`; PKCE used; redirect URI built from `PublicBaseUrl` (US5_S8); IdP unreachable → clear error page, in `tests/Winnow.Web.Tests/Auth/OidcAuthTests.cs`
- [X] T068 [P] [US5] Forwarded-headers tests: headers honoured only from `Network:TrustedProxies`/`TrustedNetworks`; ignored otherwise; plain HTTP works fully with login (US5_S9) in `tests/Winnow.Web.Tests/Network/ForwardedHeadersTests.cs`
- [X] T069 [P] [US5] Session key tests: with a `DataProtection:Key` secret, a cookie issued by one app instance is accepted by a second instance with a different data directory; without it, a key ring is created in `{DataDirectory}/keys` and reused after restart; the startup log names the source and never the key (FR-034a) in `tests/Winnow.Web.Tests/Auth/SessionKeyTests.cs`
- [X] T070 [P] [US5] Command tests: `hash-password` output verifies against `PasswordHasher` v3; `generate-key` prints a base64 256-bit key the app accepts, in `tests/Winnow.Web.Tests/Commands/CommandTests.cs`
- [X] T071 [P] [US5] `/healthz` reachable unauthenticated in `forms` and `oidc` modes, returning nothing else (US5_S10); added to `tests/Winnow.Web.Tests/Api/HealthTests.cs`

### Implementation for User Story 5

- [X] T072 [US5] Implement `AuthOptions` and validation (mode required, per-mode required keys, `PublicBaseUrl` required for `oidc`) in `src/Winnow.Web/Auth/AuthOptions.cs`
- [X] T073 [US5] Implement auth setup: cookie scheme, sliding lifetime, `Secure` from `PublicBaseUrl`, a fallback policy that requires authentication except for `/healthz`, login, callback and static assets, a 401 Problem for `/api/*`, 401 + `HX-Redirect` for htmx requests, 401 for `/events`, a client handler that requests the status fragment when the SSE stream errors (so an expired session leads to login), and the `none`-mode warning, in `src/Winnow.Web/Auth/AuthenticationSetup.cs` and `src/Winnow.Web/Pages/Shared/_Layout.cshtml`
- [X] T074 [P] [US5] Implement the forms login page and handler (`PasswordHasher` v3 verify, generic error, `returnUrl` validated as local) and the rate-limiter policy on `POST /login`, in `src/Winnow.Web/Pages/Account/Login.cshtml(.cs)` and `src/Winnow.Web/Auth/LoginRateLimiting.cs`
- [X] T075 [P] [US5] Implement OIDC setup (code flow, PKCE, scopes, callback path), `OnRemoteFailure` handling that shows a clear error page when the IdP is unreachable or returns an error (spec edge case), and `AllowedIdentityValidator` in `OnTokenValidated` (`sub` or verified `email`), plus the access-denied page, in `src/Winnow.Web/Auth/OidcSetup.cs`, `src/Winnow.Web/Auth/AllowedIdentityValidator.cs`, `src/Winnow.Web/Pages/Account/AccessDenied.cshtml`
- [X] T076 [P] [US5] Implement logout (`POST /logout`, with OIDC sign-out when the IdP supports it) in `src/Winnow.Web/Pages/Account/Logout.cshtml.cs`
- [X] T077 [P] [US5] Implement antiforgery for Razor forms, htmx (token header via layout meta tag) and cookie-authenticated API calls (`RequestVerificationToken` header → `csrf_failed` Problem) in `src/Winnow.Web/Auth/AntiforgerySetup.cs` and `src/Winnow.Web/Pages/Shared/_Layout.cshtml`
- [X] T078 [P] [US5] Implement data protection: `SecretKeyXmlRepository` (one non-expiring key from `DataProtection:Key`, auto-generation off) or file system `{DataDirectory}/keys`, with the source logged, in `src/Winnow.Web/Auth/DataProtectionSetup.cs` and `SecretKeyXmlRepository.cs` (research R10)
- [X] T079 [P] [US5] Implement forwarded headers from `Network:*` and use `PublicBaseUrl` for redirects, in `src/Winnow.Web/Network/ForwardedHeadersSetup.cs`
- [X] T080 [P] [US5] Implement the `hash-password` (interactive, no echo) and `generate-key` commands, dispatched from `Program.cs` before the host starts, in `src/Winnow.Web/Commands/`
- [X] T081 [US5] Write the multi-stage `Dockerfile`: SDK build → `aspnet:10.0` runtime; pinned `yt-dlp` binary (version logged at startup); Deno (**Verify** whether captions need it, research R2; drop it if not — *verified 2026-11-23 with yt-dlp 2026.10.26: captions download without Deno (yt-dlp only warns that this is deprecated), so leave Deno out and re-check when upgrading yt-dlp*); `curl`; non-root `app` user; `EXPOSE 8080`; `HEALTHCHECK` on `/healthz`; `/data` volume
- [X] T082 [P] [US5] Write `deploy/stack.yml` (SQLite, `replicas: 1`, `node.labels.winnow-data == true`, `winnow-data` volume, external secrets mapped to config-key targets, placeholders only)
- [X] T083 [P] [US5] Write `deploy/examples/postgres/stack.yml` (`Database:Provider=postgres`, `winnow_db_connection` + `winnow_session_key` secrets, no placement constraint) and `deploy/examples/postgres/README.md`
- [X] T084 [P] [US5] Write `deploy/examples/traefik/stack.yml` labels and `deploy/examples/traefik/README.md`, presented as one option among any proxy or none, with the `Network:TrustedNetworks` and `PublicBaseUrl` settings, and a note that `/events` is a long-lived SSE stream (no buffering; idle timeouts above `Winnow:EventHeartbeatSeconds`) (FR-038)

**Checkpoint** (met 2026-11-23: the image builds and runs as `app` uid 1654, `/healthz` healthy, yt-dlp version logged, all three stacks pass `docker stack config`): All three auth modes pass; the image builds; the stacks are valid
(`docker stack config -c`).

---

## Phase 5: User Story 2 - Track processing and submit several videos (Priority: P2)

**Goal**: Concurrent processing, durable leases and restart recovery, automatic and manual
retry, clear failure reasons, live status for many items.

**Independent Test**: Submit several URLs quickly, including invalid and no-caption ones;
each shows its own live status and reason (spec US2).

### Tests for User Story 2 (write first) ⚠️

- [X] T085 [P] [US2] Queue tests (on the persistence provider matrix): two workers race for one item and exactly one claims it; an expired lease returns the item to `Queued`; startup recovery requeues in-progress items; items with a future `NextAttemptAt` are not claimed (`data-model.md Item.LeaseOwner`, `Item.LeaseExpiresAt`, `Item.NextAttemptAt`, `Item.Status`) in `tests/Winnow.Infrastructure.Tests/Processing/ItemQueueTests.cs`
- [X] T086 [P] [US2] Retry policy tests: retryable codes auto-retry with exponential backoff up to 3 attempts, then `Failed` with `Retryable=true`; non-retryable codes fail immediately; manual retry resets attempts and failure fields (`data-model.md Item.Attempts`, `Item.Retryable`, `Item.FailureCode`) in `tests/Winnow.Core.Tests/Items/RetryPolicyTests.cs`
- [X] T087 [P] [US2] Failure message tests: every `FailureCode` has a specific, plain-language message (SC-005; `data-model.md Item.FailureMessage`) in `tests/Winnow.Core.Tests/Items/FailureMessagesTests.cs`
- [X] T088 [P] [US2] Acceptance tests US2_S1–US2_S7: second submission accepted while the first runs; statuses for both arrive on the `/events` stream; invalid URL rejected inline with nothing queued; unavailable / no-captions / blocked reasons; retry from `Failed` (signal wakes a worker immediately); restart (dispose and recreate the factory on the same DB) resumes and completes, and a reconnecting stream receives the current snapshot, in `tests/Winnow.Web.Tests/Stories/US2_TrackProcessingTests.cs`
- [X] T089 [P] [US2] Playwright test at 360×740: three quick submissions show independent live statuses, a failure reason and a working Retry button, in `tests/Winnow.E2E.Tests/US2_BatchSubmitTests.cs`

### Implementation for User Story 2

- [X] T090 [US2] Implement `ItemQueue` (claim via conditional `ExecuteUpdate`, renew/release lease, recover expired leases; no raw SQL) in `src/Winnow.Infrastructure/Persistence/ItemQueue.cs`
- [X] T091 [P] [US2] Implement `RetryPolicy` in `src/Winnow.Core/Items/RetryPolicy.cs`
- [X] T092 [P] [US2] Implement `FailureMessages` in `src/Winnow.Core/Items/FailureMessages.cs`
- [X] T093 [US2] Extend `ProcessingWorker` to N workers (`Winnow:Workers`) sharing `IProcessingSignal`, lease heartbeats, startup recovery, and the retry policy (wake at the earliest `data-model.md Item.NextAttemptAt` rather than polling), in `src/Winnow.Infrastructure/Processing/ProcessingWorker.cs` and `ProcessingOptions.cs`
- [X] T094 [US2] Implement `RetryService` and the `POST /items/{id}/retry` handler, with the Retry button shown only for retryable failures, in `src/Winnow.Core/Items/RetryService.cs` and `src/Winnow.Web/Pages/Items/Details.cshtml.cs`
- [X] T095 [US2] Show an inline invalid-URL error on the submit form (nothing queued), and list in-progress items on the home page, each row updated live via `sse-swap="item-{id}"` on the shared `/events` stream (`/events?view=rows` sends the compact row instead of the full fragment, so the existing item-page stream is unchanged; a row inserted by the htmx submit asks once for its state, so an event sent before it was bound is not lost), in `src/Winnow.Web/Pages/Index.cshtml(.cs)` and `src/Winnow.Web/Pages/Items/_ItemRow.cshtml`

**Checkpoint** (met 2026-11-23): US1, US5 and US2 all pass independently.

---

## Phase 6: User Story 3 - Browse and revisit my gists (Priority: P2)

**Goal**: Newest-first library with infinite scroll, duplicate detection, delete.

**Independent Test**: Process two videos; the library shows both newest first; a resubmit
shows the existing gist; delete then resubmit reprocesses (spec US3).

### Tests for User Story 3 (write first) ⚠️

- [X] T096 [P] [US3] Duplicate tests: the same video in any URL form returns the existing item (done or in progress) with `duplicate=true` and no new LLM call; two concurrent submissions create exactly one item (unique `data-model.md Item.VideoId` violation handled) in `tests/Winnow.Core.Tests/Items/SubmissionServiceTests.cs` and `tests/Winnow.Infrastructure.Tests/Persistence/DuplicateSubmissionTests.cs`
- [X] T097 [P] [US3] Cursor tests: opaque, stable, newest first by `data-model.md Item.Id`, invalid cursor → `invalid_request` in `tests/Winnow.Core.Tests/Items/LibraryCursorTests.cs`
- [X] T098 [P] [US3] Delete tests: removes item, transcript and gist; `LlmCallRecord.ItemId` set to null (`data-model.md LlmCallRecord.ItemId`); deleting an in-progress item cancels its work and a late result is discarded; resubmit afterwards processes afresh, in `tests/Winnow.Infrastructure.Tests/Processing/DeleteWhileProcessingTests.cs`
- [X] T099 [P] [US3] Acceptance tests US3_S1–US3_S5 (library rows show title, channel, thumbnail, duration, verdict; duplicate redirect; in-progress duplicate; delete with confirmation; next page loads), in `tests/Winnow.Web.Tests/Stories/US3_LibraryTests.cs`
- [X] T100 [P] [US3] Playwright test at 360×740: infinite scroll loads older items; delete confirmation flow; resubmitting a known URL lands on the existing gist within 2 s (SC-006), in `tests/Winnow.E2E.Tests/US3_LibraryTests.cs`

### Implementation for User Story 3

- [X] T101 [US3] Extend `SubmissionService` duplicate handling (from T057) to cover the race: catch the unique-index violation on `data-model.md Item.VideoId` and return the winning item. Redirect the UI to the existing item's page, in `src/Winnow.Core/Items/SubmissionService.cs` and `src/Winnow.Web/Pages/Index.cshtml.cs`
- [X] T102 [P] [US3] Implement `LibraryCursor` in `src/Winnow.Core/Items/LibraryCursor.cs`
- [X] T103 [P] [US3] Implement `ProcessingCancellationRegistry` (per-item cancellation tokens; the processor discards results for deleted items) in `src/Winnow.Infrastructure/Processing/ProcessingCancellationRegistry.cs`
- [X] T104 [US3] Implement `DeleteService` and the `POST /items/{id}/delete` confirmation flow in `src/Winnow.Core/Items/DeleteService.cs` and `src/Winnow.Web/Pages/Items/Delete.cshtml(.cs)`
- [X] T105 [US3] Build the library on the home page: rows (thumbnail, title, channel, duration, status, verdict), an empty state, and htmx `revealed` infinite scroll via `GET /items?cursor=…`, in `src/Winnow.Web/Pages/Index.cshtml(.cs)`, `src/Winnow.Web/Pages/Items/_ItemRow.cshtml` and `src/Winnow.Web/Pages/Items/_Rows.cshtml` (the `GET /items?cursor=…` handler is `Items/Index.cshtml.cs`; the page loader is `Rendering/LibraryPageLoader.cs`)

**Checkpoint** (met 2026-11-23): The library, duplicates and delete work; earlier stories still pass.

---

## Phase 7: User Story 4 - Use Winnow programmatically (Priority: P3)

**Goal**: The JSON API from [contracts/openapi.yaml](./contracts/openapi.yaml), with the
same rules as the UI.

**Independent Test**: With auth off, submit via the API, poll until done, and fetch a gist
that matches the UI (spec US4).

### Tests for User Story 4 (write first) ⚠️

- [X] T106 [P] [US4] OpenAPI contract test: the generated document's paths, operations, status codes and schemas match `specs/001-youtube-gist/contracts/openapi.yaml`, in `tests/Winnow.Web.Tests/Api/OpenApiContractTests.cs`
- [X] T107 [P] [US4] Endpoint tests: `POST /api/v1/items` → 202 + `Location` / 200 `duplicate=true` / 400 `invalid_url`; `GET` item with gist (enum casing per contract); `GET` list paging; `GET` transcript; `POST` retry → 202 / 409 `not_retryable`; `DELETE` → 204 / 404 `not_found`; problem bodies have a stable `code` (FR-025), in `tests/Winnow.Web.Tests/Api/ItemsApiTests.cs`
- [X] T108 [P] [US4] Acceptance tests US4_S1–US4_S3, including 401 with no state change when auth is enabled and the `RequestVerificationToken` header required for cookie-authenticated POST/DELETE, in `tests/Winnow.Web.Tests/Stories/US4_ApiTests.cs`

### Implementation for User Story 4

- [X] T109 [P] [US4] Implement API DTOs and mapping (`ItemSummary`, `ItemDetail`, `Gist`, `KeyPoint`, `Transcript`, `SubmitResult`; snake_case enum values per the contract) in `src/Winnow.Web/Api/Dtos.cs` and `src/Winnow.Web/Api/DtoMapper.cs`
- [X] T110 [US4] Implement the `/api/v1/items` endpoints using the same services as the UI, in `src/Winnow.Web/Api/ItemsEndpoints.cs`
- [X] T111 [US4] Configure built-in OpenAPI generation (`/openapi/v1.json`) with the schema names and enum values the contract test needs, in `src/Winnow.Web/Api/OpenApiSetup.cs` — *built-in generation is registered in `Program.cs` and the endpoints declare their responses in `ItemsEndpoints.cs`; enumeration values are asserted in `ItemsApiTests`, because the generated document types them as strings*

**Checkpoint**: All five stories pass independently.

---

## Phase 8: Polish & Cross-Cutting Concerns

- [X] T112 [P] Mobile layout sweep: every page (library, item, transcript, login, access denied, delete confirm) at 360×740 and 1280×800 has no horizontal scroll, touch targets ≥ 44 px, and works in light and dark (SC-008), in `tests/Winnow.E2E.Tests/MobileLayoutTests.cs`
- [X] T113 [P] Repo hygiene test: fails if the tracked files (excluding `tests/Fixtures`) contain IP addresses outside the documentation ranges, or domains other than `example.com`/`example.internal` and known public services (youtube.com, api.openai.com, etc.) (constitution: public repository), in `tests/Winnow.Core.Tests/RepoHygieneTests.cs`
- [X] T114 [P] Create the on-demand evals project (not in `Winnow.sln` test runs): 10 versioned transcripts from `tests/Fixtures` (SC-004 review sample), checks for no invented quotes, valid timestamps, verdict/audience present and a full-coverage note, run against the configured provider, in `evals/Winnow.Evals/` — *only 5 caption tracks are recorded (4 usable, 1 that must be refused as too little speech); SC-004's 10 samples need 6 more recordings (`tests/Fixtures/RecordYouTubeFixtures.cs`) and then entries in `evals/Winnow.Evals/samples.json`. The runner works and its refusal case passes; it has not been run against a real model here (no provider key)*
- [X] T115 [P] Write `scripts/container-smoke-test.sh`: build the image, run with `Auth:Mode=none` and a dummy provider, check `/healthz`, a non-root UID, the `yt-dlp` version in the log, and that no secret value appears in the logs
- [X] T116 [P] Write `README.md`: purpose, features, quick local run, configuration overview linking to `docs/configuration.md`, and the test commands
- [X] T117 [P] Write `docs/configuration.md` (from [contracts/configuration.md](./contracts/configuration.md)) and `docs/deployment.md`: SQLite pinned vs PostgreSQL any-node, the NFS/`delete` journal warning, creating secrets, `hash-password`, `generate-key`, registering an OIDC client generically, the reverse proxy (Traefik as one example). Placeholders only
- [X] T118 Run the full suite with coverage, then go through **every** uncovered line in the report: add a test, or exclude it with `[ExcludeFromCodeCoverage(Justification = "…")]` plus a matching entry in `specs/001-youtube-gist/plan.md` Complexity Tracking. No unexplained uncovered path may remain, even above the 90% floor (Principle V, research R13) — *done 2026-11-23: line coverage 100% (2251/2251) with the PostgreSQL run included; the only exclusions are `CommandLine.ReadPasswordFromConsole`, the `Problem` record and generated sources under `obj/`, each in Complexity Tracking*
- [X] T119 *(PostgreSQL half done 2026-11-23: every `Category=Persistence` test, including the queue tests, passed against PostgreSQL 17 in a container. `LiveLlm`: the `openai-compatible` adapter passed against Azure `gpt-6-luna` on 2026-12-13; the `anthropic` adapter passed the same day against Claude Haiku 5.5 and Claude Sonnet 5.5 on Amazon Bedrock.)* Run the PostgreSQL persistence pass (`WINNOW_TEST_POSTGRES` via Testcontainers) and the optional `LiveLlm` contract pass against at least one real provider of each adapter type: Azure model inference (Microsoft Foundry), its OpenAI v1 endpoint for `openai-compatible` and a Claude deployment for `anthropic`, with the variables in [quickstart.md](./quickstart.md) §1
- [X] T120 *(Swarm part done 2026-11-24, recorded in `checklists/validation.md`: Swarm deploy of both stack variants, container checks, auth and restart behaviour. SC-001 and live scenarios 1–9 done 2026-12-13 against Azure, with SC-002 and the phone check confirmed by the owner. Scenario 10 (provider switch) done 2026-12-13 between Azure and Amazon Bedrock. Deferred: the rest of the SC-004 review.)* Run the [quickstart.md](./quickstart.md) manual validation (sections 3–5), including a Swarm deploy of both stack variants; run the live scenarios and time SC-001 with a ~60-minute captioned video against Azure model inference (Microsoft Foundry) (record provider, deployment/model and seconds from submit to gist); check `dotnet format --verify-no-changes`; record all results in `specs/001-youtube-gist/checklists/validation.md`
- [X] T121 [P] Azure model inference (Microsoft Foundry) as the live provider, with no new provider type: adapter tests for the Foundry URL shapes (`/openai/v1/` for `openai-compatible`, `/anthropic` prefix for `anthropic`) in `tests/Winnow.Infrastructure.Tests/Llm/OpenAiCompatibleLlmClientTests.cs` and `AnthropicLlmClientTests.cs`; Azure examples in `contracts/configuration.md`, `docs/configuration.md`, `quickstart.md` and `README.md`; spec clarification and research R3 updated
- [X] T122 Fix: an output schema with an `$id` (the real gist schema has one) could be used only once per process, so every gist after the first failed. Found by the first live eval run. Each call now uses its own schema registry in `src/Winnow.Infrastructure/Llm/StructuredLlmClient.cs`, with a contract test for both adapters
- [X] T123 Fix: sections of a long video were dropped when the model went slightly over the 300-character limits of its working notes. The limits in `section-summary.schema.json` are now 1,000 and the prompt asks for less than 250
- [X] T124 Verdict calibration: `gist.system.txt` judges useful substance and not entertainment or genre; the eval samples can carry the verdicts to expect (`verdicts` in `evals/Winnow.Evals/samples.json`)
- [X] T125 Fix (FR-007): a page stayed on its last status when the item finished before its event stream opened or while it was disconnected, and the transcript could miss an update that followed another at once. The page now names its unfinished items in `/events?item=`, and the transcript element stays in place when its content changes; tests in `EventsStreamTests.cs` and `US1_MobileGistTests.cs`
- [X] T126 Every item shows a thumbnail, and a failed item keeps its title, channel and duration when YouTube gave them (FR-010)
- [X] T127 Test reliability: the restart test could start a second host on the same database (its fake asked the factory for services while the host was being built), and US1-S1 expected a worker to have claimed the item at once
- [X] T128 Fix (FR-007): on the home page, a late answer to a new row's status request or to Retry could overwrite a newer live update, so the row stayed on "Writing the gist". These answers now replace the row's inner element, which a live update has already removed by then (`ItemRow.razor`); tests in `US2_BatchSubmitTests.cs`
- [X] T129 Fix (FR-007), found by the owner on a phone: a video added to the open home page that finished while the phone had dropped the connection stayed on "Writing the gist". Every unfinished row now asks for its state each time the stream opens; test in `US2_BatchSubmitTests.cs`
- [X] T130 The verdict and audience are shown between the TL;DR and the key points (FR-012b, spec clarification 2026-12-13); the links in a key point no longer stretch the lines of its text
- [X] T131 Raise `Microsoft.Bcl.Cryptography`, brought in by the OpenID Connect package, past advisory GHSA-jhxf-6qff-p2jg; test hosts no longer use up the per-user limit on file watchers
- [X] T132 Fix, found by the live run of the `anthropic` adapter: a model that answered "skim" without marking any key point as worth jumping to was asked again with a message about timestamps, repeated the mistake, and the item failed with a misleading error. The prompt now requires a marked point, the retry asks for exactly that, and the error says what was wrong; tests in `GistPipelineTests.cs`
- [X] T133 Replace six eval samples with Creative Commons videos chosen for their characteristics, and take the expected verdicts from the written rules in `gist.system.txt` (`evals/Winnow.Evals/samples.json`, `Program.cs`)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (1)** → **Foundational (2)** → user stories → **Polish (8)**
- Foundational blocks every story.

### User Story Dependencies

- **US1 (P1)**: after Foundational. No dependency on other stories. The MVP core.
- **US5 (P1)**: after Foundational. Independent of US1 in code; its tests use any page
  plus `/api` routes. In practice it is done right after US1, so the MVP can be deployed.
- **US2 (P2)**: after US1 (it extends `ProcessingWorker` T058 and the pages from T061/T062).
- **US3 (P2)**: after US1 (it extends `SubmissionService` T057 and the home page T061). Independent of US2.
- **US4 (P3)**: after US1. Retry/delete endpoints reuse `RetryService` (T094) and
  `DeleteService` (T104), so complete US2 and US3 first, or stub those two endpoints.

### Within Each Story

Tests → domain/core → infrastructure adapters → web pages/endpoints → registration.
Every test task must fail before its implementation task starts.

### Parallel Opportunities

- Setup: T003–T006 together after T001–T002.
- Foundational: tests T007–T013 together; then T014–T019 together; T021 ∥ T022; T026–T028 together.
- US1: tests T030–T043 together; then T044, T045, T047, T048, T049, T051, T053, T059 together.
- US5: T064–T066 and T068–T071 together; T074–T080 together; T082–T084 together.
- US2 and US3 can run in parallel once US1 is done (different files, apart from the shared
  edits to `Index.cshtml` and `_ItemRow.cshtml`, which need coordinating).

---

## Parallel Example: User Story 1

```bash
# Tests first (all independent files):
Task: "T030 CaptionTrackSelectorTests in tests/Winnow.Core.Tests/Transcripts/"
Task: "T033 TranscriptSectionerTests in tests/Winnow.Core.Tests/Transcripts/"
Task: "T034 FaithfulnessCheckerTests in tests/Winnow.Core.Tests/Gists/"
Task: "T037 OpenAiCompatibleLlmClientTests in tests/Winnow.Infrastructure.Tests/Llm/"

# Then independent implementations:
Task: "T044 CaptionTrackSelector"
Task: "T047 TranscriptSectioner"
Task: "T048 FaithfulnessChecker"
Task: "T053 ReportedCostCapturingHandler"
```

---

## Implementation Strategy

### MVP First

1. Phases 1–2 (Setup, Foundational)
2. Phase 3 (US1): gists work locally → **STOP and validate** with quickstart §3 rows 1–3
3. Phase 4 (US5): auth, container and stacks → **deployable MVP** to the owner's swarm

### Incremental Delivery

4. US2 (batch submissions and resilience) → validate → redeploy
5. US3 (library, duplicates, delete) → validate → redeploy
6. US4 (API) → validate → redeploy
7. Polish → coverage gate, docs, full quickstart → merge to `main`

After merge: spec **1b** (GitHub Actions image build + GHCR publish, including the
scheduled `yt-dlp` refresh rebuild and the CI PostgreSQL test run).

---

## Notes

- [P] = different files and no unfinished dependencies.
- Commit after each task or logical group; commit messages reference task IDs.
- No network or live LLM calls in the default `dotnet test` run; `LiveLlm` and
  PostgreSQL runs are opt-in, by category or environment variable.
- `tests/Winnow.TestSupport` is a test-only shared library (fakes and hosts), added to the
  plan's test layout.

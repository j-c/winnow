# Implementation Plan: YouTube Gist

**Branch**: `001-youtube-gist` | **Date**: 2026-11-23 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/001-youtube-gist/spec.md`

**Partly replaced by** [spec 004](../004-interface-rearchitecture/plan.md) on 2026-12-24: the web UI is a Vue app in `ui/` that uses the HTTP API.
Razor Pages are left only for signing in and out, and htmx is gone. What this plan says about pages, fragments and `wwwroot/` is history.

## Summary

Submit a YouTube URL from a mobile-first web UI or HTTP API. Winnow fetches the video's
captions with `yt-dlp`, then produces a faithful gist via a configurable LLM: a TL;DR,
timestamped key points, and an advisory Watch/Skim/Skip verdict with "who it's for".
Long transcripts are split into sections, summarised, and combined. Processing runs in
background workers using a durable database-backed queue, and gists and transcripts are
kept in a browsable library. The app is a single ASP.NET Core (.NET 10) process with
Razor Pages + htmx with Server-Sent Events for live status, in-process event signalling for workers, optional `none`/`forms`/`oidc` authentication, and is deployed as a
one-replica Docker Swarm stack behind any (or no) reverse proxy. With PostgreSQL and a session key secret it can run on any swarm node.

## Technical Context

**Language/Version**: C# 14 / .NET 10 (LTS) — see [research R1](./research.md#r1-language-and-ecosystem)

**Primary Dependencies**: ASP.NET Core (Razor Pages, Minimal APIs, cookie + OpenID Connect
auth, rate limiting, antiforgery, forwarded headers, data protection), EF Core (SQLite + Npgsql PostgreSQL providers),
Microsoft.Extensions.AI, the official Anthropic .NET SDK, Microsoft.Extensions.Configuration.KeyPerFile,
htmx + htmx SSE extension (vendored); external binaries `yt-dlp` and Deno in the image

**Storage**: EF Core with SQLite (default; WAL or rollback journal, on a named volume at `/data`, node-pinned) or PostgreSQL (deployer's server; any node), chosen in config (FR-037a, R7). Session key from a secret, falling back to `/data/keys` (FR-034a)

**Testing**: xUnit v3, Microsoft.AspNetCore.Mvc.Testing, WireMock.Net, Microsoft.Playwright,
coverlet (≥ 90% line floor; every remaining uncovered path tested or justified) — see [research R13](./research.md#r13-testing-strategy-principle-v)

**Target Platform**: Linux container (amd64; arm64 desirable), Docker Swarm, 1 replica

**Project Type**: Web application (server-rendered UI + JSON API in one deployable)

**Performance Goals**: Gist for a ≤ 60-min captioned video within 3 min (SC-001); duplicate
lookups < 2 s (SC-006); pages usable on mobile connections

**Constraints**: Single user; no network or live LLM calls in the default test suite;
no secrets in env/stack files/images/logs; no deployment-specific details in the repo;
no cost estimation; works with or without a TLS proxy

**Scale/Scope**: One user; hundreds to low thousands of items; 2 concurrent workers by default

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-checked after Phase 1 design.*

| Principle | Status | How the plan complies |
|---|---|---|
| I. Spec-Driven Development | ✅ | Spec clarified and committed; this plan → tasks → implement. Each acceptance scenario maps to a named test (quickstart §1). |
| II. Simplicity & YAGNI (Single User) | ✅ | One process, in-process workers, no queue/cache services. SQLite by default needs no other service; PostgreSQL is optional (see Complexity Tracking). No accounts or roles. Three `src` projects justified below. |
| III. Provider-Agnostic LLM Access | ✅ | Winnow-owned `ILlmClient` port ([contracts/llm-port.md](./contracts/llm-port.md)); provider SDKs only in `Winnow.Infrastructure`, enforced by project references; per-task provider/model config; OpenAI-compatible (proxies) + Anthropic adapters; `LlmCallRecord` per call; cost only when reported. |
| IV. Faithful Gists | ✅ | Whole-transcript coverage via sectioning (R4); deterministic timestamp and quote checks (R5); partial gists say which ranges are missing; captions kept for re-verification; source link and caption kind/language shown. |
| V. Tested Core, Faked Models | ✅ | All layers tested; fakes for LLM and YouTube; adapter contract suite (WireMock by default, live opt-in); 90% coverage floor, plus every uncovered path either tested or justified in Complexity Tracking (R13); on-demand evals in `evals/`. |
| VI. Owner's Data, Owner's Secrets | ✅ | Secrets only from `/run/secrets` (KeyPerFile) or user-secrets in dev; optional auth with three modes per the constitution; only captions and video details are sent to the LLM. Export is deferred to a dedicated later feature, as constitution v1.2.0 allows: all stored data is in an open relational schema with JSON columns (no opaque formats), so it stays exportable, and export remains on the roadmap. The session key comes from a secret when one is provided, otherwise it is generated on the data volume (FR-034a, R10). |
| Tech constraints: mobile-first | ✅ | Mobile-first CSS; Playwright at 360 px with a no-horizontal-scroll check. |
| Tech constraints: Docker Swarm | ✅ | Dockerfile + `deploy/stack.yml`; health check, non-root, named volume. |
| Tech constraints: proxy-agnostic | ✅ | Plain HTTP; trusted-proxy forwarded headers; `PublicBaseUrl`; Traefik example only. |
| Tech constraints: public repo hygiene | ✅ | Placeholders only (`winnow.example.com`); no real hosts, IdP or environment details. |
| Tech constraints: LLM plans state tasks, no cost estimates | ✅ | Tasks `gist` and `section-summary`; no cost estimates anywhere. |

**Post-design re-check**: still passes. The design artifacts introduce no new services or
dependencies beyond those listed. FR-034 was resolved by the owner (FR-034a).

## Project Structure

### Documentation (this feature)

```text
specs/001-youtube-gist/
├── spec.md
├── plan.md              # this file
├── research.md          # Phase 0
├── data-model.md        # Phase 1
├── quickstart.md        # Phase 1
├── contracts/
│   ├── openapi.yaml
│   ├── configuration.md
│   ├── ui-routes.md
│   ├── llm-port.md
│   └── gist-output.schema.json
├── checklists/requirements.md
└── tasks.md             # Phase 2 (/speckit-tasks)
```

### Source Code (repository root)

```text
Winnow.sln
Directory.Build.props            # shared settings: nullable, warnings-as-errors, analyzers
Directory.Packages.props         # central package versions
Dockerfile
.dockerignore
scripts/
└── container-smoke-test.sh      # build image, health, non-root, no secrets in logs
docs/                            # configuration.md, deployment.md
deploy/
├── stack.yml                    # Swarm stack, SQLite, node-pinned (placeholders only)
└── examples/
    ├── postgres/                # any-node variant (PostgreSQL + session key secret)
    └── traefik/                 # example labels + README; one option among many
src/
├── Winnow.Core/                 # no infrastructure dependencies
│   ├── Items/                   # Item, status machine, failure codes, VideoId/URL parsing
│   ├── Transcripts/             # Transcript, segment model, track selection, sectioning
│   ├── Gists/                   # gist pipeline (single / map-reduce), faithfulness checks
│   ├── Llm/                     # ILlmClient port, LlmRequest/Result, LlmCallRecord
│   └── Abstractions/            # ICaptionSource, IItemRepository, IItemEvents, IProcessingSignal, IClock, IIdGenerator
├── Winnow.Infrastructure/
│   ├── Persistence/             # WinnowDbContext, repositories, queue claim
│   │   ├── Sqlite/              # SQLite context subclass + migrations
│   │   └── Postgres/            # PostgreSQL context subclass + migrations
│   ├── YouTube/                 # yt-dlp process adapter, json3 parser
│   ├── Llm/                     # OpenAI-compatible + Anthropic adapters, cost capture handler
│   ├── Processing/              # workers, leases/retry, in-process events + signal
│   └── InfrastructureServiceCollectionExtensions.cs
└── Winnow.Web/
    ├── Program.cs               # composition root
    ├── Configuration/           # options classes, startup validation
    ├── Commands/                # hash-password, generate-key
    ├── Network/                 # forwarded headers, public base URL
    ├── Auth/                    # mode setup, forms login, OIDC allowed-identity check
    ├── Api/                     # Minimal API endpoints, problem details
    ├── Pages/                   # Razor Pages + partials (library, item, login)
    ├── Events/                  # /events SSE endpoint
    └── wwwroot/                 # CSS, vendored htmx + SSE extension
tests/
├── Winnow.Core.Tests/
├── Winnow.Infrastructure.Tests/ # incl. shared LLM adapter contract suite
├── Winnow.Web.Tests/            # WebApplicationFactory integration, fake OIDC provider
├── Winnow.E2E.Tests/            # Playwright, 360 px + desktop
├── Winnow.TestSupport/          # shared fakes (LLM, captions, OIDC provider), app hosts
└── Fixtures/                    # recorded yt-dlp output, caption files, LLM responses
evals/                           # on-demand gist quality checks (not in default test run)
```

**Structure Decision**: A single deployable web application split into three source
projects. `Winnow.Core` holds the domain and ports, with no references to EF, HTTP or
provider SDKs. `Winnow.Infrastructure` holds adapters. `Winnow.Web` is the host. Tests
mirror these, plus an E2E project.

## Complexity Tracking

| Item | Why needed | Simpler alternative rejected because |
|---|---|---|
| Three `src` projects instead of one | Project references enforce at compile time that feature code cannot reach provider SDKs (Principle III) or infrastructure from the core | A single project relies on convention or architecture tests to enforce Principle III, which is weaker and easy to erode |
| Two database providers (SQLite + PostgreSQL) with separate migration sets | Owner needs any-node deployment (PostgreSQL) while the default deploy stays one service (SQLite), FR-037a | SQLite only can't follow the service across nodes; PostgreSQL only forces a second service on every deployer |
| External binary (`yt-dlp`) in the image | Most reliable YouTube access; needed again for spec 3 media download. Deno was left out: captions download without it (verified with yt-dlp 2026.10.26) | Pure-C# `YoutubeExplode` breaks more often when YouTube changes; it stays as a fallback adapter |
| In-test fake OIDC provider | FR-029/SC-009 need automated tests of OIDC flows without network or a real IdP | Mocking the handler skips the real protocol; running a real IdP container in tests is heavier and needs the network |
| `[ExcludeFromCodeCoverage]` on `CommandLine.ReadPasswordFromConsole` | It reads the real terminal with no echo (`Console.ReadKey` loop), which cannot run under a test host; everything else in the commands is tested through an injected reader | Faking the console adds an abstraction around a framework class for ~20 lines whose only job is to call it |
| `[ExcludeFromCodeCoverage]` on the `Problem` record | It names the problem body in the OpenAPI document and is never constructed; bodies are written by `Problems.Create` (tested through every error response) | Constructing it in a test only to execute a record declaration proves nothing |
| Generated sources under `obj/` excluded in `coverage.settings.xml` | The logging source generator emits code (`LoggerMessage.g.cs`) that is not ours to test | Counting generated code would measure the generator, not Winnow |

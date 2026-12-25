# Research: YouTube Gist

**Feature**: [spec.md](./spec.md) | **Plan**: [plan.md](./plan.md) | **Date**: 2026-11-23

Each entry records the decision, why, and what else was considered. Library versions are
pinned at implementation time; items marked **Verify** must be confirmed when the first
task touching them is implemented.

---

## R1. Language and ecosystem

**Decision**: C# on .NET 10 (LTS), ASP.NET Core.

**Rationale**: The question was whether anything in Winnow's whole roadmap (videos,
podcasts, web pages, papers, files) is a strong enough reason to override the owner's
preference for C# and dislike of Python. It isn't:

| Need (roadmap) | Python advantage | How .NET covers it |
|---|---|---|
| YouTube captions/metadata (spec 1) | `yt-dlp`, `youtube-transcript-api` | `yt-dlp` ships as a standalone binary, so it is called as a process from any language (R2). `YoutubeExplode` is a native C# fallback. |
| Multiple LLM providers (all specs) | LiteLLM, rich SDKs | `Microsoft.Extensions.AI` (`IChatClient`) gives a provider-neutral abstraction with OpenAI-compatible, Anthropic and Ollama implementations. Proxies (LiteLLM, OpenRouter) are reached over HTTP either way. |
| Audio transcription (spec 3) | `faster-whisper`, ML ecosystem | Run as a separate service, or use a hosted transcription API, called over HTTP. `Whisper.net` (whisper.cpp bindings) can run in-process. The heavy lifting is native code in both cases. |
| Web articles (spec 4) | `trafilatura`, `readability` | `SmartReader` (Mozilla Readability port), `AngleSharp`. |
| PDFs / papers (spec 5) | `PyMuPDF`, `marker` | `PdfPig` for text. GROBID (best for papers) is a Java service called over HTTP either way. Multimodal LLMs can read PDFs directly. **Python's only real edge is here**, and it is moderate. |
| Auth: forms + any OIDC, proxy-aware (spec 1) | Assembled from several libraries | First-class in ASP.NET Core: cookie auth, OpenID Connect handler (PKCE by default), forwarded-headers middleware, rate limiting, antiforgery, data protection. **Strong .NET edge.** |
| Secrets from Swarm secret files | Hand-rolled | `Microsoft.Extensions.Configuration.KeyPerFile` reads `/run/secrets/*` natively. |
| Background jobs, one deployable | Celery/RQ add Redis | `BackgroundService` in the same process. |
| Testing incl. mobile UI | pytest + Playwright | xUnit + `WebApplicationFactory` (in-memory full-stack tests) + Playwright for .NET. |

Where Python is ahead (ML and PDF tooling), the best tools are either standalone
binaries or services that are language-neutral behind an HTTP or process boundary. That
boundary also suits constitution Principle III (adapters behind owned interfaces).
Where .NET is ahead (auth, config/secrets, a single statically typed deployable), it
covers exactly the spec 1 requirements that are hardest to get right.

**Alternatives considered**:
- *Python (FastAPI)*: strongest ML/PDF ecosystem, but it is the owner's least preferred
  language, and its advantages can be used as sidecar tools. Rejected.
- *TypeScript (Node/Bun)*: one language front and back, good LLM SDKs (Vercel AI SDK).
  Weaker typing guarantees at runtime, and auth/OIDC means assembling more parts. A
  reasonable second choice, but it gives no compelling reason to leave C#.
- *Go*: small images and simple deploys, but thinner LLM/content tooling and a weaker
  server-rendered UI story. Rejected.

---

## R2. Getting YouTube captions and metadata

**Decision**: Run the standalone `yt-dlp` Linux binary as a process behind a Winnow
`ICaptionSource` interface. Fetch metadata and caption tracks with
`--dump-single-json --skip-download`, then download the chosen track in `json3` format
and parse it in C#.

**Rationale**: `yt-dlp` is the most actively maintained YouTube client and adapts fastest
when YouTube changes. Spec 3 (audio download and optionally keeping the video) needs it
anyway. `json3` gives clean timed segments, without the rolling duplicated lines that
auto-generated VTT captions contain. Track choice (FR-010): human-made captions in the
original language first, then auto-generated in the original language. Translated
tracks are never used.

**Operational notes**:
- YouTube changes break `yt-dlp` periodically, and the fix is a new `yt-dlp` release, so
  the image must be easy to rebuild. Spec 1b (CI publish to GHCR) should include a
  scheduled rebuild. The `yt-dlp` version is pinned in the Dockerfile and logged at
  startup.
- **Verified 2026-11-23 (yt-dlp 2026.10.26)**: yt-dlp warns that YouTube extraction without a
  JavaScript runtime is deprecated, but metadata and `json3` caption download both work
  without Deno. The image therefore leaves Deno out; re-check this whenever yt-dlp is upgraded.
- Blocking or rate-limiting by YouTube is reported as the retryable `youtube_blocked`
  failure. Cookie or proxy support is deliberately left out (YAGNI) until there is a need.

**Alternatives considered**: `YoutubeExplode` (pure C#, no external binary; kept as a
fallback adapter if `yt-dlp` causes trouble); calling YouTube's internal APIs directly
(fragile, so rejected); the official YouTube Data API (cannot download captions for
videos you don't own, so rejected).

---

## R3. LLM provider abstraction (Principle III)

**Decision**:
- Winnow owns an `ILlmClient` port in `Winnow.Core`: a structured-output completion
  request in, typed result plus a `LlmCallRecord` out.
- Adapters in `Winnow.Infrastructure` implement it on top of
  `Microsoft.Extensions.AI.IChatClient`. Spec 1 ships two:
  1. **OpenAI-compatible**: configurable base URL. Covers OpenAI, LiteLLM, OpenRouter,
     Ollama, vLLM and other gateways.
  2. **Anthropic** (native API).
- Configuration defines named **providers** (type, base URL, API key secret) and named
  **tasks** (`gist`, `section-summary`), each mapping to a provider, model, input token
  limit and max output tokens. `section-summary` falls back to `gist` when not set.

**Rationale**: Two adapters with different wire protocols show from day one that feature
code is provider-neutral. Having a Winnow-owned port (rather than exposing `IChatClient`
directly) keeps usage recording and capability checks in one place, and gives contract
tests a single surface. The OpenAI-compatible adapter makes "via a proxy" work with no
extra code.

**Structured output**: request JSON output against the gist schema
([contracts/gist-output.schema.json](./contracts/gist-output.schema.json)) when the model
declares support, otherwise instruct JSON in the prompt. Always validate against the
schema. On invalid output, make one repair retry, then fail with
`provider_invalid_response`. Capability (`structuredOutput: native|prompt`) is set per
task in configuration, never guessed silently.

**Usage and cost (FR-018)**: record provider, model, input/output/total tokens (when
returned), latency, outcome and error code. Cost is recorded **only** when the response
reports one, e.g. OpenRouter `usage.cost` or LiteLLM's response-cost header. The adapter
captures it through a delegating HTTP handler. No price tables, no estimates.

**Azure model inference (Microsoft Foundry), added 2026-11-26**: the provider used for
live validation (spec clarification 2026-11-26). It needs no third adapter, because
Foundry exposes both wire protocols with API-key auth:
- `openai-compatible` with `BaseUrl` = `https://{resource}.openai.azure.com/openai/v1/`
  (the `services.ai.azure.com` host also works). The v1 API takes no `api-version`
  parameter, accepts the key as a bearer token, and serves Azure OpenAI and other
  providers' models (e.g. DeepSeek, Grok) that use the OpenAI chat completions format.
  `Model` is the **deployment name**. For non-OpenAI models that lack JSON-schema output,
  set `StructuredOutput: prompt`.
- `anthropic` with `BaseUrl` = `https://{resource}.services.ai.azure.com/anthropic` (the
  SDK appends `/v1/messages`). Foundry accepts the SDK's `x-api-key` header.
- Foundry reports no cost in responses, so `ReportedCost` stays empty (FR-018).
- Entra ID (token) auth is out of scope. Models that accept only Entra ID (e.g. some
  Claude models on Foundry) need a later change, likely an optional
  `Llm:Providers:{name}:Auth` setting backed by `Azure.Identity`.

**Claude on Amazon Bedrock, added 2026-12-13**: used for the live pass of the `anthropic`
adapter. Bedrock serves the Messages API under `/anthropic` on
`https://bedrock-runtime.{region}.amazonaws.com` (models named `global.anthropic.…`) and on
`https://bedrock-mantle.{region}.api.aws` (models named `anthropic.…`), and takes an Amazon
Bedrock API key as the bearer token the SDK sends. No code was needed. Signing with AWS
credentials would need the SDK's separate Bedrock package and is out of scope.

Rejected: a dedicated `azure` provider type or the Azure OpenAI SDK. The older
`api-version` routes would need it, but the v1 routes do not, so it would add code and a
dependency for no gain. Adapter tests pin both Foundry URL shapes against WireMock.

**Verify**: the current package and namespace of the official Anthropic .NET SDK, and
whether it implements `IChatClient` directly. If not, wrap it.

**Alternatives considered**: `Semantic Kernel` (heavier and more agent-oriented than
needed); calling each provider's SDK directly from feature code (violates Principle III);
requiring a LiteLLM proxy for everything (adds a mandatory service and fails "direct or
via proxy").

---

## R4. Long transcripts (FR-015, FR-015a)

**Decision**: Map-reduce over transcript **sections**.
1. Estimate transcript tokens with a conservative characters-per-token ratio (configurable,
   default 3.0) against the task's `InputTokenLimit` minus prompt and output headroom.
2. If it fits, make a single `gist` call.
3. Otherwise, split on caption-segment boundaries into sections that fit. Run the
   `section-summary` task on each (bounded parallelism), producing notes plus candidate
   key points with timestamps. Then run the `gist` task on the combined notes to produce
   the final gist.
4. A section that still fails after retries is left out. The gist is marked `partial`,
   with the uncovered time ranges listed (FR-015).

**Rationale**: Covers the whole video regardless of the model's context window, which
matters for smaller or local models. Splitting on segment boundaries keeps timestamps
exact. A conservative character ratio is safer than per-vendor tokenizers. This is token
estimation for fitting input, not cost estimation, so it does not conflict with the
no-estimates rule.

**Alternatives considered**: truncation (rejected in clarification); requiring
long-context models (fails FR-015a); recursive multi-level reduce (YAGNI; one reduce
level handles roughly 10+ hours of video at 100k-token limits).

---

## R5. Faithfulness checks (Principle IV, FR-013, FR-014)

**Decision**: Check every model output in deterministic code before storing it:
- **Timestamps**: must be within `[0, duration)`. Each is snapped to the start of the
  nearest caption segment within a tolerance (default ±15 s). A key point outside the
  tolerance or outside the video is dropped. If fewer than the minimum number of key
  points remain, the stage is retried once.
- **Quotes**: the output schema keeps quotes in a separate field. Each must match the
  transcript text after normalising whitespace, case and punctuation. Quotes that don't
  match are removed (the key point stays without its quote), and the removal is recorded
  in the job log.
- **Skim targets**: must refer to key points that exist.

**Rationale**: Prompts alone can't guarantee faithfulness. Checks in code are
deterministic and fully unit-testable (Principle V).

---

## R6. Background processing (FR-005, FR-008, FR-009)

**Decision**: Use the `Item` table as a durable queue. A hosted `BackgroundService` runs N
workers (configurable, default 2). Each worker claims the oldest `queued` item that is due
by setting a lease (`LeaseOwner`, `LeaseExpiresAt`) in a single update. On startup, and
whenever a lease expires, in-progress items go back to `queued` and restart from the
beginning. Retryable failures are retried automatically up to 3 times with exponential
backoff before ending as `failed` with `retryable=true`, after which a manual retry is
available.

**Event-driven, not polled**: the database is the durable source of truth, and in-process
signals drive the work:
- **Waking workers**: `SubmissionService` and `RetryService` raise an in-process
  `ProcessingSignal` after committing. Idle workers wait on that signal, **or** until the
  earliest pending `NextAttemptAt`/`LeaseExpiresAt`, whichever comes first. There is no
  fixed-interval polling, so a new submission is picked up immediately. A signal lost to
  a crash doesn't matter: startup recovery claims whatever is due.
- **Status events**: every item state change (and gist completion or deletion) is
  published to an in-process `IItemEvents` broadcaster after the database commit. Each
  subscriber gets a bounded channel. On overflow the oldest events are dropped, which is
  safe because subscribers can always re-read current state. These events feed the
  web UI's event stream (R8).
- In-process signalling is valid because the stack runs exactly one replica (R7).
- **Planned transports (later features)**: Amazon SQS, Azure Storage Queues, and a
  Redis/Valkey-based option, selectable by configuration. `IProcessingSignal` and
  `IItemEvents` are Winnow-owned ports in `Winnow.Core`, so each transport is a new
  adapter in `Winnow.Infrastructure` with no change to feature code (the same pattern as
  Principle III for LLMs). Spec 1 ships only the in-process adapter. When a transport
  feature arrives, its plan must justify the queue under Principle II and decide whether
  durability stays in the `Item` table (transport as wake-up/notification only) or moves
  to the transport.

**Rationale**: Durable without extra infrastructure (Principle II). With a single replica
and SQLite, the claim-by-update is race-free. Restarting from the beginning is simpler
than checkpointing, and costs at most one extra round of LLM calls.

**Alternatives considered**: Hangfire or Quartz (extra schema and a dashboard we don't
need); in-memory `Channel<T>` (not durable, fails FR-009); an external queue (violates
Principle II).

---

## R7. Storage

**Decision**: EF Core with two providers, chosen by `Database:Provider` (FR-037a):

| | `sqlite` (default) | `postgres` |
|---|---|---|
| Where data lives | `{DataDirectory}/winnow.db` on the named volume | The deployer's PostgreSQL server |
| Swarm placement | Pinned to one node by a node-label constraint (local volumes don't follow the service) | Any node. With the `DataProtection:Key` secret, the app container is stateless |
| Journal mode | `Database:SqliteJournalMode`: `wal` (default, local disk) or `delete` (for NFS/CIFS shared volumes, where WAL is unsafe; the docs warn that network-filesystem locking is still the deployer's risk) | n/a |
| Connection | Derived from `DataDirectory` | `Database:ConnectionString` **secret** (contains the password) |

- The stack always runs **exactly 1 replica**: in-process workers and the in-memory
  login rate limiter assume a single instance. "Any node" means rescheduling, not
  scale-out.
- One `WinnowDbContext` model, with two provider-specific subclasses that each have their
  own migrations folder (EF Core migrations are provider-specific). Migrations are applied
  automatically at startup.
- Provider-neutral data access only: no raw SQL. The queue claim is a conditional
  `ExecuteUpdate` (`WHERE Id = @id AND Status = 'Queued' AND (lease expired)`) whose
  affected-row count decides who won (R6). This works the same on both providers.
- Column mapping: ULIDs are stored as `char(26)`; transcript segments and uncovered
  ranges as JSON (`TEXT` on SQLite, `jsonb` on PostgreSQL); timestamps in UTC.
- A Postgres example lives in `deploy/examples/postgres/` and uses the deployer's own
  server. Winnow does not manage the database server.

**Rationale**: SQLite keeps the default deploy to a single service (Principle II).
PostgreSQL gives the owner the any-node deployment they need without changing code.
Supporting both from the start is cheaper than retrofitting a second migration set
later, and the extra work is confined to `Winnow.Infrastructure/Persistence`.

**Alternatives considered**: SQLite only with pinning (doesn't meet the any-node need);
PostgreSQL only (makes a second service mandatory for every deployer); LiteDB or files
(weaker querying, no migrations).

---

## R8. Web UI (FR-007, FR-039)

**Replaced by** [spec 004](../004-interface-rearchitecture/research.md) on 2026-12-24: a Vue app in `ui/`, with live changes from `/api/v1/events`.
Razor Pages are left only for signing in and out. What R10 says about htmx is history as well.

**Decision**: Server-rendered **Razor Pages**, with **htmx** (vendored, served from the
app with no CDN) for partial updates, plus hand-written mobile-first CSS that uses CSS
custom properties and supports `prefers-color-scheme`.

**Live status (FR-007) uses Server-Sent Events**:
- `GET /events` is a `text/event-stream` driven by `IItemEvents` (R6). Each event is named
  `item-{id}` and carries the rendered `_Status` (or, once done, `_Gist`) HTML fragment.
  The vendored htmx SSE extension (`sse-connect` / `sse-swap`) swaps it into the page, so
  there is no custom client code.
- **Snapshot on (re)connect**: when a stream opens, the server first sends the current
  fragment for every item that isn't finished, plus every item the page names in
  `?item={id}` because it was unfinished when the page was drawn (it may have finished
  since). That covers mobile browsers dropping the
  connection in the background, and any events dropped on overflow. `EventSource`
  reconnects automatically.
- **Proxy-friendly**: a heartbeat comment every `Winnow:EventHeartbeatSeconds` (default
  15) keeps idle proxies from closing the stream. Responses set `Cache-Control:
  no-cache` and `X-Accel-Buffering: no`, and response buffering is disabled. The stream
  sits behind the same auth as pages. If a session expires, the stream's error triggers a
  status-fragment GET, which returns `HX-Redirect` to login (see R10).
- `GET /items/{id}/status` stays as a plain fragment endpoint for the initial render and
  resync. It is no longer polled on a timer.
- The JSON API (US4) stays request/response. An API event stream can come with the first
  non-browser client if it's needed.

**Rationale**: One deployable, no JavaScript build toolchain, and pages are testable as
HTML in `WebApplicationFactory` tests. SSE pushes status the moment it changes, with no
repeated requests from phones (better for battery and data). It is one-way, plain HTTP and
supported by every browser, and it passes through Traefik and other proxies without
special configuration.

**Alternatives considered**: htmx polling every 2 s (simplest, but creates constant
traffic and up to 2 s of delay); WebSockets or SignalR (two-way capability we don't
need, and harder through some proxies); Blazor Server (a persistent circuit per tab
reconnects poorly on mobile); Blazor WASM or a React SPA (separate client build, larger
download).

---

## R9. HTTP API (FR-024, FR-025)

**Decision**: ASP.NET Core Minimal APIs under `/api/v1`, returning JSON. Errors use RFC
9457 Problem Details with a stable `code` extension. The OpenAPI document is generated by
the built-in `Microsoft.AspNetCore.OpenApi` and checked against
[contracts/openapi.yaml](./contracts/openapi.yaml) by a test. Lists use cursor pagination
(newest first).

---

## R10. Authentication (FR-026 – FR-032)

**Decision**:
- **Mode selection**: `Auth:Mode` must be `none`, `forms` or `oidc`. Missing or invalid
  values, or missing mode settings, fail startup validation with a clear message.
- **Sessions**: ASP.NET Core cookie authentication. Cookies are `HttpOnly` and
  `SameSite=Lax`. `Secure` is set when the public base URL is HTTPS. Sliding expiry uses
  `Auth:SessionLifetime` (default 30 days).
- **forms**: a single username from configuration, with the password hash from a secret
  in ASP.NET Core Identity `PasswordHasher` v3 format (PBKDF2). The image includes a
  `hash-password` command to generate it. Failed logins return one generic message. A
  built-in rate limiter on `POST /login` allows 5 attempts per 15 minutes per client IP,
  plus a global cap.
- **oidc**: `Microsoft.AspNetCore.Authentication.OpenIdConnect` with authorization code
  flow and PKCE, configured from the authority (discovery), client ID and client secret.
  In `OnTokenValidated`, access is granted only if the configured claim (`sub` or
  `email`) equals the configured allowed value. When `email` is used, `email_verified`
  must be `true`. Otherwise sign-in is rejected and no session is created. There is no
  IdP-specific code.
- **CSRF**: antiforgery tokens on all state-changing requests (forms, htmx, and API calls
  made with a session cookie; htmx sends the token as a header).
- **API**: unauthenticated `/api/*` requests get `401` Problem Details, never a redirect.
- **htmx and expired sessions**: an unauthenticated htmx request (`HX-Request` header)
  gets `401` with an `HX-Redirect` header to `/login?returnUrl=<current page>`, so htmx
  navigates to login instead of silently swapping in an error. An `/events` stream error
  triggers a status-fragment request, which follows the same path.
- **none**: logs a `Warning` at startup that authentication is disabled.

**Session key (FR-034a)**: ASP.NET Core Data Protection protects the session and
antiforgery cookies. It has two sources, chosen at startup:
1. **Secret provided** (`DataProtection:Key`, a base64 256-bit key): a small read-only
   `IXmlRepository` presents one non-expiring Data Protection key built from the secret
   material, and automatic key generation is turned off. The framework still does all the
   cryptography; Winnow only supplies the key material. Every node in the swarm derives the
   same key, so sessions survive rescheduling to another node. The image includes a
   `generate-key` command that prints a suitable value.
2. **No secret**: the key ring is persisted to `/data/keys` with automatic generation and
   rotation. A key is created on first start. Sessions survive redeploys as long as the
   volume does.

The startup log says which source is in use, but never logs the key.

**Alternatives considered**: a certificate secret that encrypts a volume-stored key ring
(this doesn't help when the volume is node-local, so rejected); keeping the key ring in
the SQLite database (it would move with the data, but would tie session continuity to
storage decisions, so rejected in favour of the explicit secret).

---

## R11. Reverse proxies and HTTP (FR-035)

**Decision**: The app listens on plain HTTP (port 8080). `Winnow:PublicBaseUrl` is
required when auth is `oidc`, and is used for redirect and callback URLs and to decide
`Secure` cookies. The forwarded-headers middleware trusts `X-Forwarded-For/Proto/Host`
only from `Network:TrustedProxies` (IPs) and `Network:TrustedNetworks` (CIDRs, for Swarm
overlay networks). With nothing configured, forwarded headers are ignored. A documented
Traefik example lives in `deploy/examples/traefik/`, alongside a note that any proxy (or
none) works.

---

## R12. Secrets and configuration (Principle VI, FR-034)

**Decision**: Standard .NET configuration layering: `appsettings.json` → environment
variables → **KeyPerFile** from `/run/secrets` (optional, so it is a no-op when missing).
Each Swarm secret is mounted with a `target` file name equal to its configuration key,
for example `Llm__Providers__main__ApiKey`. For local development, use `dotnet
user-secrets`, which are stored outside the repository. Startup validation checks that
required secrets exist but never logs their values. Secret-bearing options types redact
themselves in `ToString()`.

**Rationale**: KeyPerFile is the built-in way to read Docker secrets. Using the
configuration key as the file name avoids a separate `*_FILE` indirection layer. The
constitution cites `*_FILE` only as an example of "read from files".

---

## R13. Testing strategy (Principle V)

**Decision**:
- **Unit** (`Winnow.Core.Tests`): URL parsing, caption-track selection, `json3` parsing,
  sectioning, faithfulness checks, state transitions, gist assembly. Fixtures are real
  `yt-dlp` JSON captured from videos.
- **Infrastructure** (`Winnow.Infrastructure.Tests`): one persistence test suite
  (repositories, queue claim races, cascade/set-null deletes, migrations) runs against
  real SQLite files in both `wal` and `delete` modes by default. It runs against PostgreSQL
  when `WINNOW_TEST_POSTGRES` holds a connection string (Testcontainers locally, a service
  container in CI from spec 1b). The Postgres run is required before merging any change
  under `Persistence/`;
  the `yt-dlp` adapter against a fake executable that emits fixture output; LLM adapters
  against **WireMock.Net** recorded responses, including the cost-reporting variants.
- **Adapter contract tests**: one shared test suite that every `ILlmClient` adapter must
  pass. It runs against WireMock by default and against live APIs when
  `WINNOW_LIVE_LLM=1` and credentials are present. The live run for this feature uses
  Azure model inference (Microsoft Foundry) for both adapter types (R3).
- **Integration** (`Winnow.Web.Tests`): `WebApplicationFactory` with fake `ILlmClient` and
  fake `ICaptionSource`, covering every API endpoint, UI page, auth mode, CSRF, forwarded
  headers, restart/resume and duplicate handling. OIDC is tested against a minimal
  in-process fake OpenID provider (discovery, authorize, token, JWKS) that the tests host.
- **End-to-end UI** (`Winnow.E2E.Tests`): Playwright for .NET at a 360×740 viewport (and
  one desktop viewport), checking that there is no horizontal scrolling and that key flows
  can be completed.
- **Coverage**: coverlet with a line-coverage floor of **90%** on `src/` that fails the
  build below it. The floor is a safety net, not the target. Principle V requires every
  production path to be tested, so before merge every uncovered line in the coverage
  report must either get a test or be excluded with `[ExcludeFromCodeCoverage(Justification = "…")]`
  **and** a matching Complexity Tracking entry in the plan. Unexplained gaps block merge
  even above 90%.
- **Evals** (on demand, not in the default suite): `evals/` holds a few versioned
  transcripts with expected properties, such as no invented quotes, valid timestamps and
  verdict present. They are run with `dotnet run --project evals` against a configured
  provider.
- No network or live LLM calls in the default test suite.

**Libraries**: xUnit v3, `Microsoft.AspNetCore.Mvc.Testing`, WireMock.Net,
Microsoft.Playwright, coverlet. Plain xUnit asserts (FluentAssertions v8 is under a
commercial licence, so it is avoided).

---

## R14. Container and Swarm

**Decision**: Multi-stage Dockerfile: SDK build, then runtime on
`mcr.microsoft.com/dotnet/aspnet:10.0` (Ubuntu-based, not chiseled, because `yt-dlp`
and Deno need a normal userland). The image adds the pinned `yt-dlp` binary, Deno and
`curl` for the `HEALTHCHECK`. It runs as the non-root `app` user (UID 1654).
`deploy/stack.yml` (SQLite default) defines one service with `replicas: 1`, a placement
constraint `node.labels.winnow-data == true`, the `winnow-data` named volume at `/data`,
external secrets mapped to their configuration-key file names, and a health check on
`/healthz`. `deploy/examples/postgres/stack.yml` drops the constraint and the volume
requirement, and adds the connection-string and session-key secrets. All hostnames are `winnow.example.com` placeholders. Image
publishing is spec 1b.

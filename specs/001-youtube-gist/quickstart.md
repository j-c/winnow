# Quickstart & Validation: YouTube Gist

How to build, run and check that feature 001 works end to end. Configuration keys are
defined in [contracts/configuration.md](./contracts/configuration.md), and endpoints in
[contracts/openapi.yaml](./contracts/openapi.yaml).

## Prerequisites

- .NET 10 SDK
- Docker (with Swarm mode for the deployment check)
- Playwright browsers for the end-to-end tests: `pwsh tests/Winnow.E2E.Tests/bin/Debug/net10.0/playwright.ps1 install chromium`
  (or the `dotnet tool` equivalent)
- For manual checks only: an API key for at least one LLM provider, or a local
  OpenAI-compatible endpoint

## 1. Automated tests (no network, no live LLM)

```bash
dotnet test                                    # unit, infrastructure, integration, E2E
dotnet test --collect:"XPlat Code Coverage"    # coverage gate: ≥ 90% lines on src/
```

Expected: everything passes, with no outbound network calls. Each spec acceptance
scenario has a test named after its story and scenario number (e.g. `US2_S5_NoCaptions_FailsWithReason`).

PostgreSQL persistence run (required for changes under `Persistence/`):

```bash
WINNOW_TEST_POSTGRES="Host=localhost;Database=winnow_test;Username=…;Password=…" dotnet test --filter Category=Persistence
```

Optional live adapter contract tests:

```bash
WINNOW_LIVE_LLM=1 dotnet test --solution Winnow.sln --filter-trait "Category=LiveLlm"
```

Each adapter's live test reads a key, base URL and model from the environment and skips
when the key is missing. This feature is validated against Azure model inference
(Microsoft Foundry); the model variables are deployment names:

```bash
export WINNOW_LIVE_LLM=1
# openai-compatible adapter: Foundry OpenAI v1 endpoint
export WINNOW_LIVE_OPENAI_BASEURL=https://<resource>.openai.azure.com/openai/v1/
export WINNOW_LIVE_OPENAI_KEY=<key>
export WINNOW_LIVE_OPENAI_MODEL=<deployment name>
# anthropic adapter: Claude on Foundry (for Amazon Bedrock, see contracts/configuration.md)
export WINNOW_LIVE_ANTHROPIC_BASEURL=https://<resource>.services.ai.azure.com/anthropic
export WINNOW_LIVE_ANTHROPIC_KEY=<key>
export WINNOW_LIVE_ANTHROPIC_MODEL=<claude deployment name>
dotnet test --solution Winnow.sln --filter-trait "Category=LiveLlm"
```

## 2. Run locally

```bash
cd src/Winnow.Web
dotnet user-secrets set "Llm:Providers:main:ApiKey" "<your key>"
dotnet run -- \
  --Auth:Mode=none \
  --Llm:Providers:main:Type=openai-compatible \
  --Llm:Providers:main:BaseUrl=https://api.openai.com/v1 \
  --Llm:Tasks:gist:Provider=main \
  --Llm:Tasks:gist:Model=<model> \
  --Llm:Tasks:gist:InputTokenLimit=100000
```

For Azure model inference (Microsoft Foundry), the provider used to validate this
feature, use `BaseUrl=https://<resource>.openai.azure.com/openai/v1/` and the deployment
name as `Model`. For Claude on Foundry, use `Type=anthropic` and
`BaseUrl=https://<resource>.services.ai.azure.com/anthropic`; the `anthropic` adapter was
validated against Claude on Amazon Bedrock. See
[contracts/configuration.md](./contracts/configuration.md).

Expected: a startup log warning that authentication is disabled. The app is at
`http://localhost:8080`.

## 3. Manual validation scenarios

Use a phone, or browser dev tools at 360×740.

| # | Do | Expect | Spec |
|---|---|---|---|
| 1 | Paste a captioned public video URL | Status moves queued → fetching captions → summarising → done without a reload; the gist shows TL;DR, then verdict and audience, then key points | US1-S1, FR-007 |
| 2 | Tap a key point timestamp | YouTube opens at that time (±a few seconds) | US1-S2 |
| 3 | Expand the transcript; tap a key point's transcript link | Full timed transcript; it jumps to the matching segment | US1-S4 |
| 4 | Submit the same video as a `youtu.be` link with `?t=30` | The existing gist is shown immediately; no new LLM call in the logs | US3-S2, SC-006 |
| 5 | Submit three URLs quickly: valid, `https://example.com`, a video without captions | The invalid one is rejected inline and not queued; the no-captions one fails with "no captions available"; the valid one completes | US2 |
| 6 | Submit a 2-hour+ video with a small `InputTokenLimit` (e.g. 8000) | Multiple `section-summary` calls in the logs, then one `gist`; the gist covers the whole video and is marked full | FR-015 |
| 7 | Stop the app while an item is summarising; start it again | The item finishes without resubmitting | US2-S7, FR-009 |
| 8 | Delete a gist, then resubmit the video | It disappears, then is processed afresh | US3-S4 |
| 9 | `curl -X POST localhost:8080/api/v1/items -H 'content-type: application/json' -d '{"url":"…"}'` then poll `GET /api/v1/items/{id}` | 202 + id; the item later has a `gist` matching the UI | US4 |
| 10 | Switch `Llm:Tasks:gist:Provider` to a second provider type (from an `openai-compatible` one to an `anthropic` one, e.g. Claude on Azure or Amazon Bedrock) and restart | New gists come from the new provider/model (shown in API output); no code change | SC-007 |

## 4. Auth modes

| Mode | Check | Spec |
|---|---|---|
| unset | App refuses to start, with a message saying `Auth:Mode` is required | US5-S2 |
| `forms` | Generate a hash: `dotnet run --project src/Winnow.Web -- hash-password`. Wrong password → generic error; 6 rapid failures → throttled; correct → back to the requested page; `/api/v1/items` without a cookie → 401 JSON | US5-S3/S4, FR-030 |
| `oidc` | Register client `{PublicBaseUrl}/signin-oidc` at any OIDC provider. The allowed identity gets in; a different account at the same IdP → access denied, no session | US5-S5/S6 |
| any | `GET /healthz` without auth → 200 `{"status":"healthy"}` only | US5-S10 |

## 5. Swarm deployment

```bash
docker build -t winnow:dev .
printf '%s' '<api key>' | docker secret create winnow_llm_main_key -
# (forms) docker run --rm -it winnow:dev hash-password | docker secret create winnow_password_hash -
docker stack deploy -c deploy/stack.yml winnow
```

Expected:
- The service becomes healthy, runs as a non-root user, and keeps data in the
  `winnow-data` volume.
- `docker service logs` show no secret values.
- After `docker service update --force winnow_winnow`, existing gists are still there and
  you stay logged in (the key ring persists).
- With a `winnow_session_key` secret (`docker run --rm winnow:dev generate-key | docker secret create winnow_session_key -`):
  the startup log says the session key comes from a secret, and sessions stay valid when
  the service moves to a different node.
- Without it: the log says a key was generated in `/data/keys`.

**Any-node variant**: deploy `deploy/examples/postgres/stack.yml` with `Database:Provider=postgres`,
a `winnow_db_connection` secret and a `winnow_session_key` secret. Drain the node the
service is running on (`docker node update --availability drain <node>`). The service
reschedules elsewhere with gists intact, and you stay logged in.

**Default variant**: label the data node first (`docker node update --label-add winnow-data=true <node>`).

Behind a reverse proxy: see `deploy/examples/traefik/` (an example only; any proxy works).
Set `Winnow:PublicBaseUrl` and `Network:TrustedNetworks`, then confirm that the login
redirects use the external HTTPS address and the session cookie is `Secure` (US5-S8).

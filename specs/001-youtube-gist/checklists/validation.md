# Validation record: 001-youtube-gist

Written 2026-11-23/24 during implementation, from a sandbox with Docker and no model provider key. It lists what was
checked, how, and what was **not** checked and why.

## Automated

| Check | Result |
|---|---|
| `dotnet test --solution Winnow.sln` | 793 tests: 765 passed, 0 failed, 28 skipped. The skips are the PostgreSQL persistence tests (they need `WINNOW_TEST_POSTGRES`), the optional `LiveLlm` tests and one adapter-specific case. |
| PostgreSQL persistence pass (T119, first half) | Every `Category=Persistence` test, including the queue tests, passed against PostgreSQL 17 in a container. |
| `scripts/coverage.sh`, with the PostgreSQL run included | 100% of 2,251 lines in `src/`; floor 90%. Exclusions: `CommandLine.ReadPasswordFromConsole`, the OpenAPI-only `Problem` record, generated code under `obj/`, each justified in `plan.md` Complexity Tracking. |
| `dotnet format --verify-no-changes` | Clean. |
| Browser tests (Playwright, Chromium, 360×740) | Pass, run one class at a time: US1, US2 and US3 flows, and the layout sweep on every page at 360×740 and 1280×800 in light and dark (no sideways scroll, controls ≥ 44 px, colour scheme followed). |
| OpenAPI contract test | The generated document has the contract's operations, status codes and schema properties. |
| `scripts/container-smoke-test.sh` | 10 of 10: `/healthz`, non-root (uid 1654), the image health check, yt-dlp version in the log, the auth-off warning, no secret in the log or the container environment, writable `/data`, `generate-key`, `hash-password`. |

## Quickstart §5, Swarm (single-node swarm in the sandbox)

**Default stack** (`deploy/stack.yml`, SQLite, secrets created with the documented commands): healthy within seconds; runs as uid 1654;
the log shows `yt-dlp version 2026.10.26` and `Session key: generated and kept in /data/keys`; the placeholder provider key appears
nowhere in the service logs; forms sign-in works (302 then 200 with the session, 302 without, API 401). After
`docker service update --force`: a new container, the same key file and database in the volume, and **the session cookie issued
before the update is still accepted**.

**PostgreSQL stack** (`deploy/examples/postgres/stack.yml`, PostgreSQL 17 in a container, connection string and session key as secrets,
no volume): healthy; the log shows `Database ready: PostgreSQL` and `Session key: from the DataProtection:Key secret`; the tables were
created. With **two replicas**, a session issued by one was accepted by the other (200) and refused without the cookie (302).
No secret or password appears in the service logs.

Both stacks also pass `docker stack config`.

## Not done, and why

| Item | Why |
|---|---|
| **SC-001 timing** (a ~60-minute captioned video, submit to gist) | Needs a real model provider key; none was available. Provider, model and seconds are therefore not recorded. |
| **Quickstart §3 scenarios 1–10** against real YouTube and a real model | Same. The behaviours they describe are covered by the automated acceptance tests with fakes (US1–US5 scenarios), and Playwright for the UI ones, but nothing has been run end to end with a live provider. Scenario 10 (switching provider type) was not exercised live. |
| **`LiveLlm` adapter contract pass** (T119, second half) | Needs an API key for each adapter type (`openai-compatible`, `anthropic`). The same contract suite runs against WireMock stubs in every default run. |
| **Evals against a real model** (T114) | Same. The runner works, and its refusal case passes without a model. Only 5 caption tracks are recorded, so the SC-004 sample of 10 is incomplete (see `tests/Fixtures/README.md` for recording more). |
| **A real OpenID Connect provider** | Only the in-test fake provider was used. The fake speaks discovery, PKCE authorization-code and JWKS, but a real provider may differ (for example in how it reports `email_verified`). |
| **Moving the service between nodes** | The sandbox swarm has one node. Cross-instance session validity was shown with two replicas instead of a drain. |
| **A reverse proxy** | The Traefik example was not run. Forwarded-header handling is covered by tests with a faked remote address. |

## Found and fixed while validating

- The OpenID Connect correlation and nonce cookies defaulted to `Secure`, which would have broken sign-in over plain HTTP. They now follow `PublicBaseUrl`.
- An ABA race in the queue claim: an item that was claimed, failed and re-queued between a worker's read and its write could be claimed again from stale data. The claim now also compares attempts, next-attempt time and lease.
- Hitting an unreachable database at startup ends the process with an unhandled exception and a stack trace rather than a short message. The restart policy retries it, so it recovers once the database is up; a friendlier message is a possible later improvement.

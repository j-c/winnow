# Validation record: 001-youtube-gist

Written 2026-11-23/24 during implementation, from a sandbox with Docker and no model provider key. It lists what was
checked, how, and what was **not** checked and why.

## Automated

| Check | Result |
|---|---|
| `dotnet test --solution Winnow.sln` | 807 tests: 779 passed, 0 failed, 28 skipped (2026-12-13), ten runs in a row. The skips are the PostgreSQL persistence tests (they need `WINNOW_TEST_POSTGRES`), the optional `LiveLlm` tests and one adapter-specific case. |
| PostgreSQL persistence pass (T119, first half) | Every `Category=Persistence` test, including the queue tests, passed against PostgreSQL 17 in a container. |
| `scripts/coverage.sh`, with the PostgreSQL run included | 100% of 2,255 lines in `src/`; floor 90%. Exclusions: `CommandLine.ReadPasswordFromConsole`, the OpenAPI-only `Problem` record, generated code under `obj/`, each justified in `plan.md` Complexity Tracking. |
| `LiveLlm`, `openai-compatible` adapter (T119) | Passed 2026-12-13 against Azure model inference, `gpt-6-luna`, Global Standard, native structured output. One run before that failed with HTTP 404; see "Found and fixed". |
| `LiveLlm`, `anthropic` adapter (T119) | Passed 2026-12-13 against Claude Haiku 5.5 and Claude Sonnet 5.5 on Amazon Bedrock (`bedrock-runtime` endpoint, Bedrock API key), native structured output, configuration only. |
| Evals on Claude (T114, T132) | 2026-12-13, after T132. All 11 samples gave a gist or the expected refusal on both models. Expected verdicts on four test videos (25 runs a model): `gpt-6.1-sol` 25, Claude Haiku 5.5 22, Claude Sonnet 5.5 14 (it says "skim" instead of "watch"). Haiku left out the last third of one 16-minute video in 2 of 5 runs, and 3 of its 32 calls needed the adapter's repair attempt. |
| Test videos replaced | 2026-12-13: the committed captions now come only from Creative Commons Attribution videos, credited in `tests/Fixtures/ATTRIBUTION.md`. Five eval samples changed with them, so the eval rows here that say "11 samples" used the earlier five. The new five were run on `gpt-6.1-sol` with full recordings. |
| Evals, 11 samples with full recordings (T114) | 2026-12-13, all checks passed on `gpt-6-luna` and on `gpt-6.1-sol` (10 gists and 1 expected refusal). After the verdict rules changed, four videos with an expected verdict were run 5 times each on `gpt-6.1-sol`: 20 of 20 verdicts matched. |
| Eval samples replaced (T133) | 2026-12-15: six samples replaced with Creative Commons videos, with the expected verdicts written down before the run. All 12 samples passed on `gpt-6.1-sol` with full recordings (11 gists and 1 expected refusal; 5 of 5 expected verdicts), one run. The verdict figures in the other eval rows come from earlier samples. Not rerun on Claude. |
| SC-002 (decide within 2 minutes) | Confirmed by the owner, 2026-12-13. |
| Real phone: submit, switch apps, come back | Confirmed by the owner, 2026-12-13, after T129. |
| SC-001 (61-minute talk, submit to gist) | `gpt-6.1-sol`: 40 s from the submit. `gpt-6-luna`: about 34 s, measured from an automatic retry and not from the submit. Limit 3 minutes. |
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

## Quickstart §3, live (2026-12-13, real YouTube, Azure model inference)

| Scenario | Result |
|---|---|
| Gist, timestamps, transcript from a key point, duplicate link | Checked by the owner in the browser. |
| Several at once, invalid link, too little speech, no captions, duplicate, delete and submit again | Checked through the API. |
| Long video (2 h 54 min) with a 12,000-token input limit | 11 sections. The first run lost one and said so ("partial"); after T123, coverage was full in 3 of 3 eval runs. |
| Restart while summarising | The process was killed with `kill -9`; after the start the item finished by itself. |
| Provider switch (scenario 10) | One data directory, configuration changed and the app restarted: Azure (`openai-compatible`), then Amazon Bedrock (`anthropic`), then Azure. Each new gist shows its own provider and model, older gists are kept, and neither key is in the log. |
| Logs | One record per model call with provider, model, tokens and latency. The key was not in them, nor were the prompt and caption lines searched for. |

**Accuracy seen so far**: for a video with several speakers and no speaker names in the captions, `gpt-6-luna` credited a host's
score to the guest in 6 of 6 runs, also with a prompt rule against guessing. `gpt-6.1-sol` did not do so in any of its 6 runs, and
is the model in use. Claude Sonnet 5.5 made the same mistake in 5 of 5 runs; Claude Haiku 5.5 did not mention the score.

## Not done, and why

| Item | Why |
|---|---|
| **AWS credentials (SigV4) and Anthropic's own API** | The `anthropic` adapter was run live only against Amazon Bedrock with a Bedrock API key. |
| **SC-004 review of 10 gists** (T114) | Not completed. The owner read a few gists on 2026-12-13, found no problems, and decided not to read all 10 at this stage. The automatic checks (no invented quotes, valid timestamps) pass on all 10, but they cannot show that every claim is right. |
| **A real OpenID Connect provider** | Only the in-test fake provider was used. The fake speaks discovery, PKCE authorization-code and JWKS, but a real provider may differ (for example in how it reports `email_verified`). |
| **Moving the service between nodes** | The sandbox swarm has one node. Cross-instance session validity was shown with two replicas instead of a drain. |
| **A reverse proxy** | The Traefik example was not run. Forwarded-header handling is covered by tests with a faked remote address. |

## Found and fixed while validating

- The OpenID Connect correlation and nonce cookies defaulted to `Secure`, which would have broken sign-in over plain HTTP. They now follow `PublicBaseUrl`.
- An ABA race in the queue claim: an item that was claimed, failed and re-queued between a worker's read and its write could be claimed again from stale data. The claim now also compares attempts, next-attempt time and lease.
- Hitting an unreachable database at startup ends the process with an unhandled exception and a stack trace rather than a short message. The restart policy retries it, so it recovers once the database is up; a friendlier message is a possible later improvement.
- Every gist after the first in a process failed with "Overwriting registered schemas is not permitted", because the gist schema's `$id` was registered globally on each call. Found by the first live eval run; fixed, with a contract test (T122).
- HTTP 404 (`DeploymentNotFound`) during the live runs of 2026-12-13, at first on some calls and later on all of them: the `gpt-6-luna` deployment was no longer on the Azure resource. Not a Winnow fault, but the item page says only "The provider rejected the request (HTTP 404)" and the log leaves out the provider's error code, which made it slow to diagnose.
- Sections of a long video were dropped when the model's working notes went slightly over a length limit (T123).
- A page could stay on "Writing the gist" for good when the item finished before its event stream opened or while a phone had dropped the connection, and the transcript could fail to appear. Found by following up an intermittent browser-test failure; both are reproduced by tests (T125).
- A video without captions had no title or picture in the list (T126).
- On the home page, a late answer to a status request or to Retry could undo a newer live update. Found by following up another intermittent browser-test failure, and reproduced by tests (T128).
- Phone check by the owner, 2026-12-13: a video submitted from the home page still showed "Writing the gist" after switching apps and back. The request log showed the connection dropping before the gist was done and reopening after it. Reproduced by a test and fixed (T129); the owner repeated the check on the phone and it works.
- `scripts/container-smoke-test.sh` stopped building because of a new advisory for a transitive package (T131).

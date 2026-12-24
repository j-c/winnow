# Contract: Web UI Routes

**Extended by** [spec 003](../../003-owner-taste/contracts/ui-routes.md).

Server-rendered pages (research R8). When auth is enabled, every route except `/login`,
the OIDC callback and `/healthz` requires a session. Unauthenticated page requests
redirect to login with `returnUrl`, and return there afterwards (FR-030). Every
`POST`/`DELETE` requires an antiforgery token.

All pages: mobile-first layout, usable at 360 px wide with no horizontal scrolling
(FR-039), touch targets at least 44×44 px, and light/dark following the system setting.

| Route | Method | Purpose | Spec |
|---|---|---|---|
| `/` | GET | Submit box (top) + library (newest first, infinite scroll) | US1, US2, US3 |
| `/items` | POST | Submit URL. Invalid → inline error; duplicate → redirect to the existing item; new → item appears at top with its status | FR-001–004 |
| `/items?cursor=…` | GET (htmx) | Next page of library rows | FR-021 |
| `/items/{id}` | GET | Item page: status or failure reason; when done: video details, TL;DR, verdict and audience (before the key points, FR-012b), key points (timestamp links into the video, anchor links into the transcript), completeness note, caption kind/language; transcript in a collapsed section | US1, FR-012–016b |
| `/items/{id}/status` | GET (htmx) | Status fragment (or the gist once done), used for the initial render and resync after reconnect; not polled | FR-007 |
| `/events` | GET (SSE) | `text/event-stream`. On connect, the current fragment for every unfinished item and for each `?item={id}` (repeatable: what the page showed as unfinished, so one that finished before or between connections is still updated); then one `item-{id}` event (HTML fragment) per change, plus a heartbeat comment every `Winnow:EventHeartbeatSeconds`. An item page also gets `finished` once its gist is sent, and closes the stream. `?view=rows` sends library rows; each unfinished row re-reads its state whenever the stream opens. Same auth as pages | FR-007, research R8 |
| `/items/{id}/retry` | POST | Retry a failed item | FR-008 |
| `/items/{id}/delete` | POST | Delete after a confirmation step | FR-023 |
| `/login` | GET/POST | `forms`: username/password form. `oidc`: GET starts the IdP challenge. Not available in `none` mode | FR-028–029 |
| `/signin-oidc` | GET/POST | OIDC callback (handled by middleware) | FR-029 |
| `/logout` | POST | End the session; `oidc` also signs out at the IdP if it supports it | FR-031 |
| `/access-denied` | GET | Shown when the OIDC identity is not the allowed one | FR-029 |

## States each page must render

- **Library empty**: a short prompt to paste a first URL.
- **Item queued/in progress**: the current status label and a progress indicator.
- **Item failed**: the reason in plain language, and a Retry button when it's retryable.
- **Gist partial**: a visible note listing the uncovered time ranges.
- **Auto-generated captions** or **another caption language**: a visible note.

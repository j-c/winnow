# Contract: HTTP API Changes

Changes to [openapi.yaml](../../001-youtube-gist/contracts/openapi.yaml), which stays the one API contract and is updated during implementation. Same
authentication and problem format as today. The web interface uses nothing else (FR-034), except the pages and forms for signing in and out.

## Session

`GET /api/v1/session` (`getSession`) → 200:

| Field | Meaning |
|---|---|
| `signedIn` | `true` with a session. `false` on a copy without protection, where there is nothing to sign out of |
| `csrfToken` | The value for the `RequestVerificationToken` header, which every change made with a session cookie needs. Null without a session |
| `version` | The version of Winnow, such as `v1.2.3`. Null for a build that has none (since 2026-12-31) |
| `commit` | The commit that it was built from. Null when it does not run from an image (since 2026-12-31) |

401 when a session is needed and there is none. A change that is refused because of its token (400 `csrf_failed`) can be sent again after reading this
once more, for example after signing in again.

## Live changes

`GET /api/v1/events` (`followChanges`) → 200 `text/event-stream`. Replaces `/events`, which sent HTML.

| Event | Data | When |
|---|---|---|
| `ready` | `heartbeatSeconds`, `interfaceVersion` | First. From here on no change is missed: read now what you want to follow |
| `item` | An `ItemSummary` | An item is new, or its status, details, suggestion, rating or watched mark changed |
| `deleted` | `id` | An item was deleted |
| `check` | `running`: `startedAt`, `total`, `done`, or null | A check started, went on or ended. After null, read `GET /api/v1/taste/check` |
| `alive` | `{}` | Every `heartbeatSeconds` |

- The stream sends neither a snapshot nor what happened before it was opened. After a lost connection, open it again and read again.
- An `item` event says how the item is now. Several quick changes may arrive as one state twice.
- When nothing arrived for two and a half times `heartbeatSeconds`, treat the connection as lost.
- `interfaceVersion` changes when the web interface was updated. Other clients can ignore it.
- 401 without a session, where one is needed. A session that ends does not close a stream that is open; the next one is refused.
- Not to be buffered by a proxy, as today (`X-Accel-Buffering: no`).

## Changed shapes

| Shape | Change |
|---|---|
| `ConsideredRating` | New `itemId`: the gist that the rating belongs to; null when it was deleted |
| `RatingPage` | New `total`: how many ratings there are in all |
| `Rating` | New `tldr`: the TL;DR of the rated gist, also when it was deleted. Today only the page of one rating shows it |

## Changed behaviour

- Saving or removing a rating and the watched mark are announced as `item` events. They were not announced before. Forgetting all ratings at once
  is not announced, and neither is anything about a deleted gist.
- Answers under `/api` carry `Cache-Control: no-store`.
- Any other address under `/api` answers 404 `not_found` as a problem, and 401 without a session.

## Removed

`/events`, `/taste/export` (use `/api/v1/taste/export`) and the addresses that forms and page fragments used, such as `/items/{id}/status`. They were
never part of the documented API. The release notes name them, since a script may use them all the same.

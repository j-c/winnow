# Contract: HTTP API Changes

Changes to [openapi.yaml](../../001-youtube-gist/contracts/openapi.yaml), which stays the one API contract and is updated during
implementation (research R13). Same authentication, antiforgery and problem format as today (FR-034).

## Changed shapes

`ItemSummary` and `ItemDetail`:

| Field | Change |
|---|---|
| `verdict` | Now nullable for a finished item: there may be no suggestion |
| `closeCall` | New, boolean |
| `ownersVerdict` | New, `watch` \| `skim` \| `skip` \| null |
| `watched` | New, boolean |

`Gist`:

| Field | Change |
|---|---|
| `verdict`, `verdictReason` | **Removed**; see `suggestion` |
| `keyPoints[].worthJumpingTo` | Stays; computed from the current suggestion |
| `additions` | New. `null`: never made; `[]`: watching adds nothing. Items: `startSeconds`, `videoUrl`, `what`, `kind` (`substance` \| `filler`), `worthJumpingTo` |
| `suggestion` | New, nullable: `id`, `verdict`, `reason`, `closeCall`, `withAdditions`, `provider`, `model`, `createdAt`, `tasteChangedSince`, `ratingsConsidered[]` (`id`, `title`, `verdict`), `ratingsRemovedSince` |
| `suggestionState` | New: `ready` \| `pending` \| `failed` |
| `rating` | New, nullable: a `Rating` |

Removing the two fields breaks clients of v0.1.0. That is allowed before 1.0 and goes into the release notes.

`Rating`: `id`, `itemId` (null for a deleted gist), `title`, `videoUrl`, `maker`, `contentKind`, `durationSeconds`, `verdict`, `reasons[]`,
`words`, `watched`, `suggested` (`verdict`, `reason`, or null), `ratedAt`.

## New operations

| Operation | Result |
|---|---|
| `PUT /api/v1/items/{id}/rating` with `verdict`, `reasons?`, `words?`, `watched?`, `suggestionId?` | 200 `Rating`. 409 `not_finished` when the item is not done |
| `DELETE /api/v1/items/{id}/rating` | 204 |
| `PUT`, `DELETE /api/v1/items/{id}/watched` | 204. Sets or removes the watched mark, rated or not |
| `POST /api/v1/items/{id}/suggestion` | 202 `ItemDetail` with `suggestionState: pending`. 409 `not_finished`. *Since [spec 005](../../005-gist-tags/contracts/api.md): starts nothing while the whole gist is being made again* |
| `DELETE /api/v1/items/{id}?forgetRating=true` | 204. Without the parameter a rating is kept |
| `GET /api/v1/taste/description` | 200 `text`, `isDefault`, `defaultText`, `defaultChanged`, `updatedAt` |
| `PUT /api/v1/taste/description` with `text` | 200. 400 when blank or over 4,000 characters |
| `DELETE /api/v1/taste/description` | 204: back to the default |
| `GET /api/v1/taste/ratings?cursor=&limit=` | 200, a page of `Rating`, newest first, deleted gists included |
| `GET`, `PUT`, `DELETE /api/v1/taste/ratings/{ratingId}` | For ratings whose gist was deleted, too |
| `DELETE /api/v1/taste/ratings` | 204: all ratings, with everything kept for them |
| `GET /api/v1/taste/export` | 200, the [export file](./taste-export.md) as a download |
| `GET /api/v1/taste/check` | 200 `plan` (`gists`, `missingAdditions`, `modelCalls`), `running`, `unfinished` and `latest` (each nullable) |
| `POST /api/v1/taste/check` | 202. 409 `check_running`. 409 `nothing_rated` |
| `DELETE /api/v1/taste/check` | 204: stops the running one |

`PUT …/rating` replaces the whole rating; without `watched`, the mark stays as it is. `suggestionId` is the suggestion the client showed; without it, the current one is meant. An ID that
does not belong to the item gives 400.

`modelCalls` counts two calls for each gist and one for each part of the captions that a missing list is written from. Repeats after an error come on
top.

`running` has `startedAt`, `total` and `done`. `unfinished` is the last check when it was stopped or interrupted; it also has `state`, `endedAt`
and its tokens.

`latest` has `finishedAt`, `provider`, `model`, `inputTokens`, `outputTokens`, `tasteChangedSince`, `tooFew` (under 10), `failed`, and for `default` and `current` each:
`agreed`, `of`, `byVerdict`, `watchedAgreed`, `watchedOf`. It also has `wrongSkips`, `wrongSkipsMarkedClose` and `differences[]`.

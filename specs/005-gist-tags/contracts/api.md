# Contract: HTTP API

Adds to `/api/v1` ([spec 001](../../001-youtube-gist/contracts/openapi.yaml), [spec 003](../../003-owner-taste/contracts/api.md)). The rules for
authentication, the antiforgery header and problem details are the same.

## `Gist` (changed)

Three new fields, in `GET /items/{id}` and wherever a whole gist is returned:

| Field | Type | Meaning |
|---|---|---|
| `tags` | array of string | All tags in their order. Empty when the gist has none |
| `reprocessState` | `none`, `pending`, `failed` | Whether the gist is being made again |
| `reprocessFailure` | `Failure` or null | With `failed`: `code`, `message` in plain words, `retryable` |

`ItemSummary` does not change: the list has no tags, and a gist that is being reprocessed is `done` in it.

## `POST /items/{id}/reprocess` (new, `reprocessItem`)

No body.

| Answer | When |
|---|---|
| 202, `ItemDetail` | It will be made again; `reprocessState` is `pending`. The same answer when it already was |
| 401 | Not signed in |
| 404 | No such item |
| 409, `not_finished` | The item has no finished gist |

The gist in the answer, and in every later one until the new gist is ready, is the old one.

## `POST /items/{id}/suggestion` (changed)

While `reprocessState` is `pending` it answers 202 and starts nothing: the new gist brings a new suggestion.

## Events

No new kind. The message for a changed item is sent when reprocessing is asked for, when it is done, and when it has failed.

# Data Model: Interface Rearchitecture

**Feature**: [spec.md](./spec.md) | **Plan**: [plan.md](./plan.md)

## Stored data

Nothing changes: no table, no column, no migration. The entities are those of specs [001](../001-youtube-gist/data-model.md) and
[003](../003-owner-taste/data-model.md). An older database opens as it is (FR-005).

## What the page keeps in memory

All of it is gone when the page is closed or reloaded. Nothing is written to the browser's storage (FR-025).

| State | Holds | Comes from | Changed by |
|---|---|---|---|
| **Library** | Pages of `ItemSummary`, newest first, 50 at a time | `GET /items` | `item` and `deleted` events; own changes |
| **Gist** | One `ItemDetail` for each visited gist | `GET /items/{id}` | Read again after an `item` event; own changes |
| **Transcript** | Lines of each visited gist | `GET /items/{id}/transcript` | Never, after it was read |
| **Taste**, **Ratings**, **Check** | As in the API | `GET /taste/…` | Own changes; `check` events |
| **Draft** | Text that is typed and not saved | The owner | Typing, saving, choosing to leave |
| **Connection** | connected, lost, or signed out | The stream and any answer | R6 of [research.md](./research.md) |
| **Session** | Whether there is one; token for changes | `GET /session` | Read again when a change is refused for its token |
| **Layout** | phone, tablet, desktop or wide | Window and screen | Turning or resizing |
| **Place** | First block on the screen; position in the library | Scrolling by the owner | R9 of research.md |

`item` events carry the row for the library, so list and gist never wait for each other. Own changes go to both at once (FR-026).

## Fields with rules

| Field | Rule |
|---|---|
| `Draft.reason` | At most 500 characters. Empty is allowed and removes the words |
| `Draft.description` | Not blank, at most 4,000 characters |
| `Draft.correction` | A verdict is required; the words follow `Draft.reason` |
| `Layout.name` | `phone`, `tablet`, `desktop` or `wide` |
| `Connection.state` | `connected`, `lost` or `signedOut` |
| `Session.signedIn` | Required |
| `Session.csrfToken` | Null without a session |
| `ConsideredRating.itemId` | Null when the gist was deleted |
| `Rating.tldr` | Required |
| `RatingPage.total` | Required, 0 or more |
| `Ready.heartbeatSeconds` | Required, 1 or more |
| `Ready.interfaceVersion` | Required; only to be compared |
| `CheckProgress.running` | Null when no check runs |

The server checks the first three as well.

## Rules

### Library

- An `item` event replaces the row with the same ID. An unknown ID is put on top when it is newer than the first row, or when there is
  none. An unknown older one is ignored, because its page has not been loaded.
- A `deleted` event, or an answer 404, removes the row and the gist. If that gist is open, the page says that it is gone, at the next thing done
  with it.

### Draft

One for each field: the reason of a gist, the description, the words of one rating, and a correction as a whole.

| State | Shown | Leads to |
|---|---|---|
| none | nothing, or "Saved" after saving | typing → unsaved |
| unsaved | "Not saved yet", Save is on | Save → saving; typing back to what is saved → none |
| saving | "Saving…", the field stays usable | answer → none, or unsaved when more was typed meanwhile; failure → failed |
| failed | "Not saved", with the reason and Save | Save → saving |

- An update from the server changes what is saved and never a draft.
- The draft of a gist ends without a question when the owner deletes that gist here, and the description's when it is reset (FR-025b).
- When the gist was deleted elsewhere, its draft stays in the field until the next thing done with the gist. The page then says that the gist is
  gone, and the draft ends, because it can no longer be saved.

### Rating

- A change sends the whole rating: what was last saved, plus the change. A draft is part of it only when Save was pressed.
- Changes to one gist are sent one after the other.
- The order of the buttons and their words follow spec 003: "Agree" first, then "Should be …"; after a rating the three verdicts.

### Leaving

Asked when a draft exists and the address would change, or on signing out. Not asked for a jump inside the same gist, for example into the
transcript.

### Layout

| Layout | When | What scrolls |
|---|---|---|
| phone | Shorter side of the screen under 600, or window under 768 | The page |
| tablet | 768 to 1279 | Each column |
| desktop | 1280 to 2399 | Each column |
| wide | 2400 and up | Each column |

## New in the API

`Session`, `ConsideredRating.itemId`, `RatingPage.total`, `Rating.tldr` and the live events: [contracts/api.md](./contracts/api.md).

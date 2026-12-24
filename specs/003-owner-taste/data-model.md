# Data Model: The Owner's Taste

**Feature**: [spec.md](./spec.md) | **Plan**: [plan.md](./plan.md)

Changes to the model of [spec 001](../001-youtube-gist/data-model.md). Same rules: one database (SQLite or PostgreSQL), UTC times, ULID keys.

```text
Item 1 ── 0..1 Transcript
  ├────── 0..1 Gist 1 ── 1..* KeyPoint        (Gist: + Additions, − verdict)
  ├────── 0..* Suggestion                     (newest is current)
  └────── 0..1 Rating ──▶ Suggestion          (the one it answers)
                 └── 0..* CheckResult *── 1 TasteCheck

TasteDescription (0..1 row)        TasteText (by hash) ◀·· Suggestion.TasteHash
```

## Item (changed)

| Field | Type | Rules |
|---|---|---|
| `RemovedAt` | timestamp? | Set when a rated item is deleted and its rating kept (FR-008, research R9) |
| `SuggestionState` | enum | `Ready`, `Pending`, `Failed`. Only meaningful when `Done`. Default `Ready` |
| `WatchedAt` | timestamp? | Set when the owner opens the source from Winnow or says that they watched it; cleared when they say that they did not (FR-005) |

- The unique index on `VideoId` covers only rows with `RemovedAt IS NULL`.
- A global query filter hides removed items. The taste page, the export, the rating selection and the check read them on purpose.
- Removing clears `SubmittedUrl` (set to the canonical link), `ThumbnailUrl`, `PublishedAt` and the failure fields. Title, channel, length,
  gist, transcript, suggestions and rating stay. Its model call records lose their link to it, as for any deleted item.
- `ContentKind` is a constant, `video`, in code. It becomes a column when a spec brings a second kind.

### Suggestion state (a finished item)

```text
             redo                     claimed by a worker, verdict made
   Ready ──────────▶ Pending ──────────────────────────────────────▶ Ready
     ▲                 │  ▲
     │                 │  └── restart: the lease is cleared, still Pending
     │                 ▼ verdict or additions could not be made
     └──── redo ──── Failed        (an earlier suggestion stays the current one)
```

- A new item becomes `Done` when its verdict was made (`Ready`) or could not be made (`Failed`, FR-016).
- The **current suggestion** is the newest one that is not of an earlier gist (`Suggestion.OfEarlierGist`). "No suggestion" means that there is
  none. `Failed` with a current suggestion means that a redo failed.
- `Pending` uses the lease fields that the item already has. A second redo while `Pending` changes nothing.

## Gist (changed)

| Field | Type | Rules |
|---|---|---|
| `Additions` | JSON? | `[{ startSeconds, what, kind }]`. `null`: never made (a gist from before this feature). `[]`: made, and watching adds nothing (FR-012) |
| `Verdict`, `VerdictReason` | removed | Moved to `Suggestion` |

`KeyPoint.WorthJumpingTo` is removed as well; the marks are in `Suggestion.JumpTo`.

**Validation of an addition** (FR-010, FR-011)
- `startSeconds` is snapped to the start of a caption within the tolerance, as for key points (001 FR-013). If there is none, it is dropped.
- `what` is not blank and under 200 characters. `kind` is `Substance` or `Filler`.
- Sorted by start, at most 12.
- `Additions` can be set once, from `null`. Nothing else in a gist can change after it was stored.

## Suggestion (new)

A verdict made by Winnow. What it says is never changed after it was stored (research R8). Only when a kept rating moves to a new item do
`ItemId` and `OfEarlierGist` change.

| Field | Type | Rules |
|---|---|---|
| `Id` | ULID | PK |
| `ItemId` | ULID | FK → `Item` (cascade delete) |
| `OfEarlierGist` | bool | `true` when it came with a kept rating from a gist that was deleted. Such a suggestion is never shown as current, and its marks are never shown: they point into the earlier gist |
| `Verdict` | enum | `Watch`, `Skim`, `Skip` |
| `Reason` | string(1000) | One sentence |
| `CloseCall` | bool | Only `true` with `Skip` |
| `JumpTo` | JSON | `[{ target: keyPoint \| addition, ordinal }]`. At least one with `Skim`, otherwise empty. Never filler |
| `WithAdditions` | bool | `false` for suggestions from before this feature |
| `TasteHash` | string(64)? | SHA-256 of the description used. `null` for suggestions from before this feature |
| `RatingIds` | JSON | IDs of the ratings that were given to the model |
| `Provider`, `Model` | string | As for a gist |
| `CreatedAt` | timestamp | |

## Rating (new)

| Field | Type | Rules |
|---|---|---|
| `Id` | ULID | PK |
| `ItemId` | ULID | FK → `Item` (cascade delete), **unique** (FR-003) |
| `Verdict` | enum | The owner's |
| `Reasons` | JSON | Any of `gist_was_enough`, `needed_the_detail`, `not_my_interest`, `entertainment_only`; no duplicates |
| `Words` | string(500)? | The reason in the owner's own words; blank is stored as `null` |
| `SuggestionId` | ULID? | FK → `Suggestion`: the one that was on the screen. `null` when there was none |
| `RatedAt` | timestamp | When the verdict was last set. Changing only a reason does not move it |

- Agreeing is not stored: the owner agrees when `Verdict` equals the verdict of the suggestion.
- Kind, length, maker (FR-004) and the watched mark (FR-005) come from the item, which lives at least as long as its rating.
- Maker: `ChannelUrl` where known, otherwise `ChannelName` without regard to case.

### Life of a rating

| Event | Effect |
|---|---|
| Item deleted, rating kept | The item gets `RemovedAt`; everything calibration needs stays |
| Item deleted, rating forgotten; or the kept rating is removed later | The row is deleted with everything that belongs to it |
| Video submitted again | A new item. When it is done, the rating moves to it with the suggestion it answers, which is marked as `OfEarlierGist`, and with the watched mark. The removed item is deleted (FR-009). This also happens when the new verdict failed: the new item then has no suggestion |
| The new attempt fails | Nothing changes for the kept rating |
| Rating of an item in the library removed | Only the rating is deleted |

## TasteDescription (new)

No row, or one.

| Field | Type | Rules |
|---|---|---|
| `Id` | int | Always 1 |
| `Text` | string(4000) | Not blank |
| `EditedFromDefaultHash` | string(64) | The default when the owner last saved. Different from today's default: Winnow says that it has changed (FR-025) |
| `UpdatedAt` | timestamp | |

No row means that the default is in use, so an update of Winnow brings the new default by itself. A reset deletes the row.

## TasteText (new)

The descriptions that suggestions were made with.

| Field | Type | Rules |
|---|---|---|
| `Hash` | string(64) | PK, SHA-256 of the text |
| `Text` | string(4000) | |
| `IsOwners` | bool | `true` rows are deleted when the owner resets the description (SC-009) |
| `CreatedAt` | timestamp | |

## TasteCheck and CheckResult (new)

| `TasteCheck` | Type | Rules |
|---|---|---|
| `Id` | ULID | PK |
| `State` | enum | `Running`, `Finished`, `Stopped`, `Interrupted` |
| `Total`, `Done` | int | Rated items, for the progress |
| `Provider`, `Model` | string | |
| `TasteHash` | string(64) | The description that was checked |
| `InputTokens`, `OutputTokens` | int | Sum of all its calls, additions included (FR-031) |
| `StartedAt`, `EndedAt` | timestamp | |

| `CheckResult` | Type | Rules |
|---|---|---|
| `CheckId`, `RatingId` | ULID | PK together. Both cascade: a result goes away with its rating |
| `OwnersVerdict` | enum | As it was during the check |
| `Watched` | bool | As it was during the check |
| `DefaultVerdict`, `CurrentVerdict` | enum? | Both `null` when the item failed; it then counts for neither |
| `DefaultCloseCall`, `CurrentCloseCall` | bool | |

- At most one `Running` check. A check that is `Running` at startup becomes `Interrupted`.
- Only the latest `Finished` check is kept, with the running or latest unfinished one beside it.
- Removing all ratings also deletes the checks.

## LlmCallRecord (changed)

`Task` can also be `verdict` or `additions`. A new nullable `CheckId` (set to null on delete) links the calls of a check, for its tokens.

## Values that are computed and not stored

- **Time shares** (research R2): from the starts of key points and additions; each lasts until the next one starts.
- **Similar length** (FR-019): between half and twice the length of the new item. An unknown length is similar to nothing.
- **Ratings for a verdict** (FR-019): every rating with a gist except the item's own. More than the limit: same maker, then same kind and
  similar length, then the rest, each group newest first, until the limit is reached. They are given to the model newest first.

## Migrations

One migration for each provider and delivered step, because every step can be merged and run on its own:

| Migration | Step | Contents |
|---|---|---|
| `SeparateVerdicts` | Foundation | `Item.SuggestionState`, `Gist.Additions`, `Suggestion`, `TasteText`; existing verdicts are moved |
| `Ratings` | US1 | `Rating`, `Item.RemovedAt`, `Item.WatchedAt`, the unique index on `VideoId` for items that are not removed |
| `TasteDescription` | US3 | `TasteDescription` |
| `TasteChecks` | US5 | `TasteCheck`, `CheckResult`, `LlmCallRecord.CheckId` |

`SeparateVerdicts` moves existing data in this order:

1. Add the new tables and columns.
2. For each gist, insert a `Suggestion` with its verdict, reason, provider, model and time, `WithAdditions = false`, `TasteHash = null`, and
   `JumpTo` from the key points that were marked. The item's own ID is a valid ID for it, and older than any later one.
3. Drop the moved columns.

Existing gists have `Additions = null` and `SuggestionState = Ready`. Going back would lose suggestions and ratings, so the release notes advise
a backup.

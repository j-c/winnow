# Data Model: Tags on Gists

**Feature**: [spec.md](./spec.md) | **Research**: [research.md](./research.md)

Adds to the models of [spec 001](../001-youtube-gist/data-model.md) and [spec 003](../003-owner-taste/data-model.md).

## GistTag

A subject of a gist. New table `GistTags`.

| Field | Type | Rules |
|---|---|---|
| `GistItemId` | text, 26 | The gist. Deleted with it (cascade) |
| `Ordinal` | int | 1 to 5; from the particular to the general (FR-001) |
| `Name` | text, 30 | As shown, in lower case. 1 to 30 characters, one to three words (FR-003) |
| `Key` | text, 30 | `Name` in compatibility form (NFKC), lower case, without spaces, hyphens and dashes (FR-006). 1 to 30 characters |

- Primary key: `GistItemId`, `Ordinal`. Unique: `GistItemId`, `Key`. Index: `Key`.
- Rows with the same `Key` are the same tag, and normally have the same `Name`. Gists made at the same time can store two spellings; whoever looks
  for the `Key` finds both.
- A gist without rows has no tags. That is no error and has no mark.
- **Library tag** (not stored): a `Key` with its `Name` and the number of other gists that have it. Of two spellings, the one
  that more gists have counts, and then the first in the alphabet.

### From the model's answer to tags

In this order; what is dropped is counted in the log, without its text (FR-025).

1. Trim, make one space of several, and put it in lower case.
2. Drop: empty, more than 30 characters, more than three words, a key that is empty or has more than 30 characters ("½" becomes three), and
   the words watch, skim, skip and video.
3. Drop what has the key of an earlier one.
4. Keep the first five.
5. If the library has the key, take its spelling.

Nothing left means that the tags could not be made.

## Item (changed)

| Field | Type | Rules |
|---|---|---|
| `ReprocessState` | text, 16 | `None` (default), `Pending`, `Failed` |
| `ReprocessFailure` | text, 40, null | A `FailureCode`; set only with `Failed` |
| `ReprocessAttempts` | int | Automatic tries that failed; 0 (default) to 2. A request sets it to 0 |
| `ReprocessAfter` | time, null | With `Pending`: do not try again before this time |

All four are written only by the methods of the repository and queue for reprocessing, never by `UpdateAsync` (research R6). `LeaseOwner` and
`LeaseExpiresAt` are used as for a new suggestion.

```text
Done, None or Failed ──request──▶ Done, Pending ──worker──▶ (lease) ──all made──▶ Done, None    (gist, tags, suggestion replaced)
                                       ▲                       │
                                       ├──temporary error──────┤  at most 2 times, waiting in between
                                       ├──restart, lease lost──┤
                                       │                       └──other error──▶ Done, Failed   (old gist untouched)
```

- A request needs status `Done`. While `Pending`, another one changes nothing.
- A worker takes an item only when its `SuggestionState` is not `Pending`.
- `UpdatedAt` changes; `Id`, `CreatedAt` and `CompletedAt` do not, so the place in the list stays (FR-021).

### Replacing a gist

One transaction, and only if the item is still there and the worker still holds it:

1. Gist and key points: old rows out, new rows in.
2. Tags: the new ones, or the old ones again when none could be made.
3. All earlier suggestions of the item: `OfEarlierGist = true`. Then the new suggestion.
4. Item: `ReprocessState = None`, `SuggestionState = Ready`, lease released.

`Ratings`, with their `SuggestionId`, `Items.WatchedAt` and `Transcripts` are not touched.

Item, gist and suggestion are read one after the other. If `UpdatedAt` of the item changed in between, they are read again, so that nobody gets the key
points of one gist with the suggestion of the other.

## Removing and deleting

| | Tags |
|---|---|
| Item deleted | Deleted with the gist |
| Item removed, rating kept | Deleted in the same transaction, and `ReprocessState` becomes `None`; the gist stays for the rating (003 FR-008) |

## Migration

One for each provider, named `Tags`: the table, its indexes and the four columns. Existing items get `None`, and existing gists have no tags. Nothing
else changes, and nothing is sent to a model.

## Export

Tags are plain text in a table of their own, so they stay exportable (constitution VI). The taste export does not contain them.

# Data Model: Playing Videos inside Winnow

**Feature**: [spec.md](./spec.md) | **Research**: [research.md](./research.md)

Nothing new is stored, and there is no migration. `Item.WatchedAt` ([spec 003](../003-owner-taste/data-model.md)) is set by one more way, through the
request that exists. What follows lives in the page only, and is gone when the gist is left.

## Playback (in the page)

There is at most one.

| Field | Meaning | Rules |
|---|---|---|
| `itemId`, `videoId` | What is open | Null when nothing is |
| `phase` | See below | |
| `time` | The video's time in seconds | Null until the video plays for the first time. After a jump it is the moment asked for, until the player is there |
| `askedFor` | The moment of the last press | Where "Watch on YouTube" leads while `time` is null |
| `playedSeconds` | Added up while the player is open | Starts at 0 with every opening |
| `hint` | Whether a press in the player is needed | Goes when the video plays |
| `refusedItemId` | The item whose video YouTube has refused | Stays when the message is closed. Null again when the gist is left |

### Phases

| Phase | Shown |
|---|---|
| `closed` | The picture with "Play video", or without it when this item is `refusedItemId` |
| `starting` | The player, which loads. Nothing is "Now playing" |
| `playing` | The player. The current entry says "Now playing" |
| `paused` | The player. The current entry says "Paused" |
| `refused` | The message that YouTube does not play it here |
| `failed` | The message that it could not be played or loaded, with "Try again" |

| From | To | When |
|---|---|---|
| `closed` | `starting` | A time or "Play video" is pressed, and this item is not `refusedItemId` |
| `starting` | the same | Another time is pressed: it takes the place of the one asked for. The limits below go on |
| `starting`, `paused` | `playing` | The player says that it plays (state 1) and has named this video |
| `playing` | `paused` | State 2 |
| `playing`, `paused` | the same | A time is pressed: jump and play, without `starting`. State 3 (loading) |
| `starting`, `playing`, `paused` | `refused` | Error 100, 101 or 150 |
| `starting`, `playing`, `paused` | `failed` | Another error |
| `starting` | `failed` | Not one message for 10 seconds after the press |
| `failed` | `starting` | "Try again", or a time is pressed. With a new frame |
| `starting`, `playing`, `paused` | `closed` | State 0 (ended) |
| any | `closed` | "Close player", another gist, the list on a phone, another page |

While the open gist is `refusedItemId`, its times lead to YouTube, also after the message was closed (FR-025).

**Limits**, only in `starting`, and the same for a new player and for one that is kept:
- 10 seconds from the press that opened it to the first message after it, or it is `failed`
- 4 seconds from that message to playing or loading, or the `hint` appears

A player that is paused sends nothing, so silence means nothing in any other phase.

### What counts as playback

For two messages after one another, both in state 1, with the times `t1` and `t2` of the video, `d` seconds apart, at the speed `r`:

- counted if `0 < t2 − t1 ≤ d × r + 0.5`; then the smaller of `d` and `(t2 − t1) / r` is added
- otherwise nothing: a jump, a video that stands still, an advertisement

When `playedSeconds` is **more than** the configured number, the mark is requested once for this opening. The request can be repeated without harm.

## Current entry (in the page)

- **Entries**: the list under "Key points" as it is shown: key points and marked parts of what watching adds, in the order of the video.
- **Current**: the last entry with `startSeconds ≤ time + 0.5`. None while `time` is null, before the first entry, and in `closed`, `refused` and
  `failed`. Of two with the same time, the last. *Since [spec 007](../007-marked-points/data-model.md#current-entry-changed) one that begins at the end
  of a marked part does not count while only the marked points play.*
- **In sight**: at least a pixel of it is below the bar or the docked player and above the lower edge of what scrolls.
- **Following**: the current entry was in sight when the owner last scrolled, or when it became the first current one. *Since
  [spec 007](../007-marked-points/data-model.md#current-line-new) the page of a phone follows either the key points or the transcript.*

| Event | Page |
|---|---|
| Another entry becomes current, following | Moves as little as needed so that the whole entry is in sight, or its beginning |
| Another entry becomes current, not following | Does not move; "Back to now" has the new time |
| The owner scrolls | Does not move; following is asked anew. Not while the window changes its size ([research R5](./research.md#r5-keeping-the-place)) |
| "Back to now" | Shows the current entry; follows |
| Another layout, while following | Shows the current entry |
| A time or "Play video" is pressed and the player stands above the text | Shows the player; "Back to now" leads to the entry |
| A new gist after reprocessing | Current is found among the new entries, by the time |

## Setting

`WinnowOptions.WatchedAfterSeconds`: whole number, 0 to 3600, default 3 ([contracts/configuration.md](./contracts/configuration.md)).

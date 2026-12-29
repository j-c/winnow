# Data Model: Playing Only the Marked Points

**Feature**: [spec.md](./spec.md) | **Research**: [research.md](./research.md)

Nothing new is stored, there is no migration, and the HTTP API does not change. What follows lives in the page only. It adds to the
[data model of 006](../006-video-player/data-model.md).

## Marked part

Calculated from a gist and its suggestion, again whenever one of them changes.

| Field | Meaning |
|---|---|
| `start` | The time of a marked point: an entry with `worthJumpingTo`, key point or addition |
| `end` | The smallest time after `start` of any entry under "Key points" or any addition of the kind `filler`. Null when there is none: the part ends with the video |

- In the order of the video. Marked points with the same time are one part.
- **Length of all parts**: the sum of `end − start`, with the video's length for a missing end. Unknown when that is needed and not known.
- **In words**: under 60 seconds "under 1 min", otherwise rounded to whole minutes. Nothing when it is unknown.
- **Part at a time `t`**: the last part with `start ≤ t + 0.5`, if `t < end`. The half second is that of 006: a player may stop just before the moment
  that was asked for.

## Way of playing

Two fields more than the playback of 006:

| Field | Meaning |
|---|---|
| `part` | The marked part that plays, or null for the whole video. Null whenever no video is open |
| `hasBegun` | Whether the video has been in `part`. False whenever the player is sent somewhere, true as soon as it has arrived (below). True at once when `part` is set without sending it |

| Event | `part` afterwards | The video |
|---|---|---|
| "Play the N marked points" | The first | Opens at its start |
| "Play video", or a time or the strip while closed | Null | Opens there |
| A time or the strip is pressed, `part` set, inside a part | That part | Goes there, plays |
| The same outside of all parts, or `part` is null | Null | Goes there, plays |
| "Whole video" | Null | Nothing |
| "Marked points", inside a part | That part | Nothing |
| "Marked points", outside | The next part that begins after this moment, or else the first | Goes to its start, plays |
| "Next" | The next part. In the last one nothing happens | Goes to its start, plays |
| "Previous", more than 3 seconds after the start of the part | The same | Goes to its start, plays |
| "Previous", otherwise | The one before, or else the same | Goes to its start, plays |
| `part` is null: the player says any time, or the parts change | Null | Nothing |
| `part` set: the player says a time inside a part | That part | Nothing |
| `part` set: it says a time outside, and the owner has moved it | Null | Nothing |
| `part` set: it says a time outside while it plays, it got there by playing, and `hasBegun` | The next part | Goes to its start |
| The same in the last part | Null | Is closed, as at its end |
| `part` set: it says a time outside while it plays, and not `hasBegun` | The same | Nothing: it is still on its way |
| `part` set, the parts change: this moment is in one of the new ones | That part | Nothing |
| `part` set, the parts change: it is in none, or there are none | Null | Nothing |
| "Try again" | The same | Opens where it was |
| Another layout, pause, "Watch on YouTube" | The same | As in 006 |

**This moment** is `time`. It is `askedFor` as long as `time` is null, and also while `part` is set and not `hasBegun`: a player that is slow to get
there may say the old time for longer than the 3 seconds below, and that time lies at the end of the part before, where another entry begins
(FR-018).

What the player says counts here only when it has arrived where Winnow sent it (006: `jumpedAt` is null), and not while `time` is null. 006 takes it
as arrived after 3 seconds at the latest, even if it still says the old time. That is why `hasBegun` is needed: otherwise a slow connection would skip
a part.

**The video has been in `part`** when the player, sent to `askedFor` `d` seconds ago, says a time `t` at the speed `r`, and one of these holds:

- `t` is inside `part`
- `askedFor − 0.5 ≤ t ≤ askedFor + d × r + 0.5`: it can have played there from where it was sent. This counts when nothing was said until a short part
  was over. An old time from elsewhere in the video does not meet it

**The owner has moved it**, for a time `t` after a time `u`, `d` seconds after one another, at the speed `r`:

- `t < u − 0.5`, or `t > u + d × r + 0.5`
- with `d = 0` if the video was paused at `u`

## Current entry (changed)

As in 006, with one more rule: while `part` is set, only entries that begin before its end count. So an entry that the video merely touches at the end
of a part never becomes current.

## Current line (new)

- **Current line**: the last line of the transcript with `startSeconds ≤ time + 0.5`, by the same rule as for entries. Also while paused.
- **Following**, in a column of its own: true after every press that sends the video somewhere. Asked anew when the owner scrolls: is the current line
  in sight?
- **Following**, on a phone: the page follows the key points if the current entry is in sight, otherwise the transcript if the current line is,
  otherwise nothing. Asked when the first entry or line becomes current, and anew when the owner scrolls or opens or closes the transcript. Not asked
  when the video goes on or is sent somewhere, so a page that follows goes along.

| Event | Transcript in its column | Page of a phone |
|---|---|---|
| Another line becomes current, following | Stands still if this line and the three after it are in sight; otherwise the line goes to the upper edge | The same, if it follows the transcript |
| The same, not following | Does not move | Does not move |
| The owner sends the video somewhere | Goes to that line, by the same rule | The same, if it follows the transcript; otherwise it does not move for it |
| "Back to now" | Goes to the line; follows | Goes to what was followed last, or else to the key point; follows that |
| Another layout, while following | Goes to the line | As in 006 |

# Contract: Web Interface

Changes the contracts of [spec 004](../../004-interface-rearchitecture/contracts/ui.md) and [spec 005](../../005-gist-tags/contracts/ui.md).
Everything that is not named here stays, the buttons "Suggest again", "Reprocess" and "Delete" included. *They moved into a menu after this spec.*

## Where the player stands

| | Tablet and up | Phone, upright | Phone, on its side | Low and narrow, such as at 400% zoom |
|---|---|---|---|---|
| Nothing played yet | Picture and row at the top of its column | Picture and row in the gist, after the line with the verdict | The same | The same |
| Open | Player and row in the same place | Docked under the bar; the picture in the gist is away | Right half; the text scrolls in the left | At the top of the gist, scrolls with it. Pressing a time or "Play video" first brings the player into sight |

- The exact limits are in [research R4](../research.md#r4-where-the-player-stands).
- Shape 16:9, never less than 200 × 200 px. Docked, it is as wide as the window, or as wide as leaves a third of the height for the text.
- Order in the document, for Tab and screen readers: list, gist, video, transcript, as before.
- Nothing lies on the player but a question, and the opened list of the tablet layout.

## The row under it

52 px, there from the start. *Since [spec 007](../../007-marked-points/contracts/ui.md#under-the-video) there is a strip above it, and more in
it for a gist with marked points.*

| State | Left | Right |
|---|---|---|
| Closed | | "Play video", "Watch on YouTube" |
| Closed after a refusal | | "Watch on YouTube" |
| Open | The hint, if there is one | "Watch on YouTube", "Close player" (×, 44 × 44 px) |
| Refused | | "Watch on YouTube", "Close player" |
| Failed | | "Try again", "Watch on YouTube", "Close player" |

- The hint "Press play in the player." may take two lines.
- "Watch on YouTube" leads to the second that is playing, or that was asked for. It pauses the player and marks the video as watched.
- The messages for "refused" and "failed" stand where the player was ([research R7](../research.md#r7-when-it-cannot-be-played)).

## Times

In the key points, in "What watching adds" and in the transcript. Links to that moment on YouTube.

| | Ordinary press, tap, Enter | Middle button, Ctrl, Cmd, Shift, Alt | The browser's own menu |
|---|---|---|---|
| Normal | Plays from there in Winnow | YouTube; marked as watched, and the player in Winnow pauses | YouTube; Winnow is not told |
| After a refusal | YouTube; marked as watched | The same | The same |

Name: "Play from 1:00", or "Open on YouTube at 1:00" after a refusal.

## The current key point

- Background, bar at its side and time in the colours for "now", and the words "Now playing" or "Paused" under the time. Their room is always there, so
  no text moves when another one becomes current.
- "Back to now · 1:00": a button in the middle of the lower edge of the gist, while the current one is out of sight. It takes the focus only when it is
  pressed; then the focus goes to the current entry's time. Its room at the end of the gist is always there, and it never leaves the gist.
- The page moves at once, without sliding.
- The line of the transcript that a key point led to has a bar in the colour of the text, and no yellow.

## Focus and screen readers

- Pressing a time leaves the focus on it. "Play video" goes away when it is pressed, so the focus goes to the player.
- "Close player", and the end of a video with the focus in the player, put it on "Play video", without scrolling. After a refusal, on "Watch on
  YouTube".
- When a message takes the place of a player that has the focus, the focus goes to the first button under the message. "Try again" goes away when it is
  pressed, so the focus goes to the player. A focus anywhere else stays where it is.
- The player's frame is named "Video player". Tab leads into it and out of it.
- The current entry has `aria-current`. That it changed is not announced.
- The hint is a polite message. "Refused" and "failed" are announced at once.

## Policy

`frame-src https://www.youtube-nocookie.com` is added. Until a video is started, a page loads from Winnow and `ytimg.com` only.

# Contract: Web Interface

Changes the [contract of spec 006](../../006-video-player/contracts/ui.md). Everything that is not named here stays. Messages to YouTube's player
([contract](../../006-video-player/contracts/player.md)) and the HTTP API stay as they are.

## Under the video

From top to bottom: picture or player, strip, row or rows.

### The strip

24 px high, as wide as the video, with 8 px at each side. In every gist with entries under "Key points" whose video has a known length. In a column
its room is always there.

| Part of it | Looks like |
|---|---|
| The video | A thin line |
| An entry that is not marked | A short tick |
| A marked part | A bar in the colour of the marks, higher than a tick, from its start to its end and at least 5 px wide |
| The current entry | Higher than the others, in the colour for "now", with an outline |

- A press on a marked part plays that part. A press anywhere else plays from the nearest entry ([data model](../data-model.md#way-of-playing)). After
  a refusal it opens YouTube there, like the times.
- Hidden from screen readers, and no stop for Tab: the times in the list do the same.
- Not there while the player is docked in a window lower than 500 px, or beside the text in one lower than 333 px.

### The row

| State | Without marked points | With marked points |
|---|---|---|
| Closed | As in 006 | "Play video", "Play the 3 marked points · 4 min", "Watch on YouTube" |
| Closed after a refusal | As in 006 | "Watch on YouTube" |
| Open, marked points | – | "Previous marked point", "Next marked point", switch, "Watch on YouTube", "Close player" |
| Open, whole video | As in 006 | Switch, "Watch on YouTube", "Close player" |
| Open, a press is needed in the player | As in 006 | Hint, "Watch on YouTube", "Close player". There is nothing to switch before it plays |
| Refused, failed | As in 006 | As in 006 |

This is also the order for Tab.

- **Column from 470 px**: one row of 52 px in every state. What plays stands on the left, "Watch on YouTube" and "Close player" on the right.
- **Narrower column**, as on a tablet held upright: with marked points two rows of 52 px, in every state. "Watch on YouTube", the hint and "Close
  player" stand in the second one.
- **Phone, open**: one row of 52 px. Under 340 px, margins and gaps are halved. If that is still too little, for example with "10 of 12" and wide
  letters, the switch gives some of the margin around its words. Nothing overlaps.
- **Phone, open, at the very top of the page**: the room of one row stays empty under the docked player, because the picture in the text has a row
  more. Without it, the text would jump up when a video opens there, and down again afterwards.
- **Low and narrow** (400% zoom): the row is as wide as the window, not as the player.

### Words

| | With room | With little room; what is left out stays there for screen readers |
|---|---|---|
| Second button | "Play the 3 marked points · 4 min" | "3 marked points · 4 min" |
| One marked point | "Play the marked point · 1 min" | "marked point · 1 min" |
| Switch, marked points play | "Whole video", **"Marked point 2 of 3"** | "Whole", **"2 of 3"** |
| Switch, whole video plays | **"Whole video"**, "Marked points" | **"Whole"**, "Marked" |
| Link | "Watch on YouTube" | "YouTube", and in a row narrower than 380 px a sign |

Little room is a row narrower than 380 px, and always the open row of a phone. The link has little room only beside the switch, in the open row of a
phone. Everywhere else it has all its words. The minutes are left out when the length is unknown.

In a column of 470 to 639 px, where all of it stands in one row, "Play the", "Marked point" before a number, and "Watch on" are left out in the same
way: "Whole video", **"2 of 3"**, "YouTube".

### Controls

- The switch is a group named "What plays" of two buttons with `aria-pressed`, like the verdict. Pressing the chosen one does nothing.
- "Previous marked point" and "Next marked point" are signs of 44 × 44 px, there only while the marked points play. In the last part, "Next" has
  `aria-disabled` and looks like it, stays where it is, and keeps the focus.
- When these two go away and one of them had the focus, it goes to the chosen button of the switch.
- Pressing any of them leaves the focus on it. "Play the 3 marked points" goes away, so the focus goes to the player, as with "Play video".
- Moving on to the next part is not announced and moves no focus.

## The transcript

| Line | Looks like | For screen readers |
|---|---|---|
| That is being spoken, or was when the video was paused | Background for "now", its time filled in the colour for "now" and bold | `aria-current="true"` |
| That a key point led to | A bar at its side in the colour of the text, as in 006 | `aria-current="location"` |
| Both | Both looks | `aria-current="true"` |

- **"Back to now · 8:36"** also stands at the lower edge of the transcript's column, while the current line is out of sight there. It works like the
  one of the gist; the focus goes to the time of the line. Its room at the end is always there.
- On a phone there is one "Back to now". Its time is that of where it leads.
- The transcript moves at once, without sliding, and only when the current line or one of the three after it is not in sight.

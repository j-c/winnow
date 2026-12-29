# Research: Playing Only the Marked Points

**Feature**: [spec.md](./spec.md) | **Plan**: [plan.md](./plan.md)

R1 to R6 rest on a prototype of 2026-12-29: Winnow's own interface with this feature built roughly into it, an invented library, and the stand-in for
YouTube's player from spec 006, in Chromium, Firefox and WebKit. YouTube's real player was tried with a freely licensed film in Chromium and Firefox.
The prototype is thrown away. No new dependency, no change of the HTTP API, and nothing new that is stored came out of it.

## R1. How a marked part ends

**Decision**: Winnow ends a part itself. When a message of the player says a time at or after the end of the part, Winnow sends the player to the next
part with the same message as for a pressed time. There is no clock between the messages.

**Rationale**: The player tells the time several times a second (006, R2). That is exact enough:

| | A part was left after its end by | The next one played after |
|---|---|---|
| Stand-in, three engines | 0.03 to 0.25 s | at once |
| Real player, Chromium and Firefox, next part already loaded by YouTube | 0.06 to 0.27 s | 0.4 to 0.9 s |

The longest gap between two messages that 006 saw is 0.66 s, which is within the second of FR-005 too. At double speed the same gap is 1.3 s of the
video, so FR-005 now counts the second by the clock.

In the sandbox the real player did not load a part that was over a minute away and gave up with error 5. The sandbox often does that with videos, also
without this feature, so it is no sign of a fault here. How long YouTube takes there on an ordinary connection is measured by hand (quickstart §3).

**Alternatives considered**

- *Telling YouTube's player where to end* (`endSeconds`): it would stop by itself, also when messages come late. But YouTube documents that a later
  `seekTo` cancels it. So each part would have to be loaded as a new video, and switching to the whole video would load it again, which FR-010 and
  FR-012 forbid.
- *A timer until the end of the part*: saves about a fifth of a second, and goes wrong whenever the video stops without a message.

## R2. The end of a part, or the owner's own move

**Decision**: Both show up as a time outside the marked parts. It was the owner if the video cannot have got there by playing since the last message:

- more than half a second back, or
- further ahead than the time since the last message × speed + half a second. While it was paused, no time counts.

Then the whole video is chosen (FR-009). Otherwise the part is over, and the next one begins. Nothing is decided while the player is still on its way
to a moment that Winnow asked for, nor while it is paused.

**Rationale**: The rule needs no message that YouTube might change, and it also holds when messages come late, as in a page in the background: then
much time has passed, and the video may have got further. 006 has the same rule for what counts as playback, with the same half second. In the
prototype, 23 steps with all ways to start, switch, skip, press and move, playing and paused, at double speed and through a change of the layout, came
out right in all three engines.

**A slow jump**: if a player loads for longer than 3 seconds and still says where it was, 006 believes it. The prototype then took the part that had
not begun yet for over, skipped it, and closed after the next one. So a part can only be over when the player has been in it (`hasBegun`). With that,
the same trial skipped nothing, also with 8 seconds of loading, and the 23 steps came out right again. YouTube's player was only seen to say the old
time once after a jump (006, `contracts/player.md`), so this is a precaution.

**Silence over a whole part**: "has said a time inside the part" alone is too strict. With a part of 3 seconds and 5 seconds without a message, the
first time that was said lay after the part, which then never ended: the video played on through what is not marked. So a time also counts that the
video can have reached by playing from where it was sent. Measured from the start of the part instead, the same fault came back after a press in the
middle of a part. With the rule as it is in the data model, parts of 1 to 60 seconds ended after 1.5 to 25 seconds of silence, and slow jumps ahead
and back still skipped nothing. This was tried without a browser.

**Known limit**: whoever moves the video by less than half a second, or moves it on in the player at the very moment when a part ends, gets the next
part.

**If an advertisement runs** within a part and reports a time of its own, this rule takes it for a move of the owner. Then "Whole video" is chosen,
which can be seen and undone with one press. What the player really says is not known (006, validation).

## R3. Where parts begin and end

**Decision**: As in FR-004, calculated in the page from the gist: key points, marked parts of what watching adds, filler, and the length of the video.

**Rationale**: The API gives all of it already. A new field would be one more thing to keep in step, and nothing else needs it.

**Measured** in 39 gists of eight public videos from earlier evaluations, for all 378 key points in them, in seconds:

| A part ends at | Median | 75% | 90% | Longest | Over 3 min |
|---|---|---|---|---|---|
| The next key point | 95 | 177 | 385 | 874 | 24% |
| **Or where filler begins** | 73 | 163 | 330 | 807 | 21% |
| Or where anything of what watching adds begins | 53 | 84 | 177 | 484 | 9% |

Filler comes before the next key point in 29% of them. The third way is shorter still, but it cuts off explanations that belong to the point.

The last part has no end when nothing comes after it. It then ends with the video, by the player's own message, and not by the length that Winnow
knows, which can differ by a second.

## R4. The strip and the row under the video

**Decision**: A strip of 24 px between the picture or player and the row, in every gist. What is under it depends on the place:

| | Gist without marked points | Gist with marked points |
|---|---|---|
| Column from 470 px | One row, as today | One row, open and closed alike |
| Narrower column | One row, as today | Two rows of 52 px, open and closed alike |
| Phone, open | One row, as today | One row, with short words |
| Phone, closed | The buttons wrap, as today | The same, with one more button |

The two ways of playing are one switch with two buttons, "Whole video" and "Marked point 2 of 3", like the verdict's. The chosen one is filled.

**Rationale**: Closed and open have the same height, so nothing moves in the columns when a video starts, ends or is switched (measured at 768, 820,
1440 and 3440 px: not a pixel). On a phone the docked player grows by the strip only, for all gists alike, so one limit is enough for when it can be
docked.

**Measured** in the open row of a phone with marked points, with short words and every control at least 44 × 44 px. Phones have different fonts, so it
was measured with letters 15% wider as well:

| Row | "Watch on YouTube" is | Room to spare | With wider letters |
|---|---|---|---|
| 393 px | "YouTube" | 50 px | 30 px |
| 360 px | a sign | 48 px | 35 px |
| 320 px | a sign | 8 px | 5 px too little |

With the word, 360 px had room for the usual font only, so the limit for the sign is 380 px. In rows under 340 px, which are phones of 320 px and half
of a small phone on its side, the margins and gaps are halved. That gives 16 px more. This last step is calculated and not tried.

| Window | Strip while open | Text that is left |
|---|---|---|
| 360 × 740, 360 × 640 | yes | 404, 304 px |
| 360 × 480 | no | 168 px, over a third |
| 740 × 360, on its side | yes | beside it |
| 640 × 320, on its side | no | beside it |
| 320 × 180 (400% zoom) | yes, it scrolls with the text | all |

Without its strip in low windows, the limits of 006 (464 px docked, 308 px beside) stay as they are. With it, they would be 500 and 333, and phones
that have a docked player today would lose it.

At 400% zoom the player is 200 px wide, and the row did not fit under it. There the row is as wide as the window.

**Changed after the owner tried it** (2026-12-29): every column with marked points had two rows at first, so that all words fit into the narrowest.
In a wide one that looked broken, while a phone had one row. Measured with the longest words ("12 marked points · 45 min", "10 of 12"):

| | Usual letters | 15% wider |
|---|---|---|
| Closed, all words | 530 px | 593 px |
| Open, all words | 570 px | 621 px |
| Closed, short words | 440 px | 463 px |
| Open, "Whole video" and otherwise short words | 449 px | 466 px |

So there is one row from 470 px, with all words from 640 px. That is every window from 1280 px, and a tablet on its side. The hint does not fit beside
the switch there, so it takes its place, as on a phone.

**Alternatives considered**: *"Previous" and "Next" on both sides of the strip*: 20 px more on every phone. *A line of text for the state*: no room at
360 px. *Short words everywhere*: "2 of 3" says too little to whoever sees it for the first time, and wide columns have room.

## R5. Pressing the strip

**Decision**: On a marked part, that part. Anywhere else, the nearest entry. The strip is hidden from screen readers and has no stop for Tab.

**Rationale**: "The nearest entry" alone, as the spec had it, was wrong for long parts: near the end of a marked part, the next key point is nearer
than the beginning of the part, and the whole video would have been chosen. FR-015 says it now.

WCAG 2.2 allows targets of any size and place when the same can be done with another control on the page. The times in the list do that, with 44 × 44
px.

## R6. Following the transcript

**Decision**: The rules of 006 for the current entry and for "in sight", applied to lines. One thing is new in `place.ts`, `showAhead(block, last)`:
if the block and all up to `last` are in sight, nothing moves. Otherwise the block goes to the upper edge. `last` is the third line after the current
one.

**Rationale**: Bringing each line into sight with as little movement as possible, as for key points, would keep the current line at the lower edge and
move the text with each one. To the upper edge, the text stands still for as long as possible:

| | 1440 × 900 | 768 × 700 |
|---|---|---|
| Lines spoken | 8 | 8 |
| Times the transcript moved | 1 | 2 |
| Moments at which the line or the three after it were not in sight, of 90 | 0 | 0 |
| Pixels that the gist moved by it | 0 | 0 |

The same in all three engines. Scrolling away stopped it, "Back to now" brought it back.

**Three hours**: with 3,175 lines, frames came every 16 to 17 ms while it played, 99% of them within 35, the longest 52, in three engines. Automatic
captions can have two or three times as many lines, so the test uses 8,000. If that is too slow, the highlight is set on two lines directly instead of
drawing the list.

**The highlight**: the line has the background for "now", and its time is filled. The line that a key point led to keeps its bar. So they differ in
shape, and a line can have both. For screen readers the current line is `aria-current="true"` and the other one `aria-current="location"`.

**Not tried: a phone**, where key points and transcript scroll together. The rule is FR-023. It uses the same functions and is built last, with tests
of its own.

## R7. Tests

**Decision**: As in 006: rules without I/O in Vitest, everything else in Playwright with the stand-in, in three engines. The stand-in learns three
things: to say nothing for some seconds while it plays on, as a page in the background may experience it; to take long for a jump and say the old time
meanwhile; and to tell a test which stretches it has played.

**Rationale**: The default tests may not need YouTube (FR-029). Parts in the tests are a few seconds long, or the test moves the video to just before
the end, so that no test has to wait for a real part.

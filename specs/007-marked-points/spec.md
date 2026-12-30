# Feature Specification: Play Only the Marked Points

**Feature Branch**: `007-marked-points`

**Created**: 2026-12-29

**Status**: Implemented (2026-12-29), released as v0.7.0; what was tried is in [validation.md](./checklists/validation.md)

**Input**: User description: "Play only the marked points of a video inside Winnow. On a gist whose suggestion marked parts as worth jumping to, a
second play button ('Play the N marked points') plays just those parts one after another and moves on by itself; the owner can switch between the
whole video and the marked points while playing. A strip under the video (never over it) shows where the key points and marked parts are, with the
current one highlighted; pressing a tick plays from there. Marks can be on key points and on parts of 'What watching adds'; both count. The
transcript is followed and highlighted like the key points. Builds on spec 006 (player, following, docked player on a phone). Out of scope, for
later specs: readable transcript paragraphs, previous and next gist, resume positions, keyboard shortcuts, settings screen, the phone's full-screen
watch view, archived copies, key point pictures." The design comes from
[docs/design/interface-redesign](../../docs/design/interface-redesign/README.md) ("the design research" below).

## Clarifications

### Session 2026-12-29

- Q: What comes after the player: the marked points, a readable transcript, other kinds of content, or moving between gists? → A: The marked points.
  A transcript in paragraphs can wait, because the new layout makes the present one reasonable. Moving between gists is not very useful for now: a
  gist is usually reviewed shortly after it was made, one at a time.
- Q: What does the transcript need, then? → A: To be followed and highlighted while the video plays, like the key points.
- Q: While only the marked points play, is there a button to skip the rest of a part? → A: Yes, "Previous" and "Next", which go through the marked
  points.
- Q: What happens when the last marked part is over? → A: The player closes and the picture is back with both play buttons, as at the end of a video.
- Q: While only the marked points play, I press the time of a key point that is not marked. What happens when that one is over? → A: The video plays
  on, because Winnow has switched to the whole video. The same holds for every other moment outside the marked parts that the owner chooses.

## User Scenarios & Testing *(mandatory)*

In this spec, a **marked point** is an entry among the key points that says "worth jumping to": a key point, or a part of what watching adds. Its
**marked part** is the stretch of the video from its time to where FR-004 says that it ends.

### User Story 1 - Play only what is worth it (Priority: P1)

Winnow says Skim and has marked three points. I press "Play the 3 marked points · 4 min". The first one plays. When it is over, the second one
begins without my doing anything, and then the third. After four minutes I have seen what is worth seeing of a video of twenty.

**Why this priority**: This is what the feature is for. A Skim tells me today what to jump to, and leaves the jumping to me: I have to notice where
each part ends, look for the next mark and press its time.

**Independent Test**: With a gist that has three marked points, at 360 and 1440 px, press the button once and touch nothing. The three parts play in
the order of the video, nothing between them is heard, and the picture is back after the last one.

**Acceptance Scenarios**:

1. **Given** a finished gist with three marked points, **When** I open it, **Then** "Play the 3 marked points" stands beside "Play video" and says how
   many minutes that takes, and nothing plays.
2. **Given** that button, **When** I press it, **Then** the player opens as with "Play video" and plays from the time of the first marked point.
3. **Given** a marked part that plays, **When** it is over, **Then** the next marked part begins by itself in the same player.
4. **Given** two marked points of which the second begins where the first one ends, **When** the video gets there, **Then** it simply goes on.
5. **Given** the last marked part, **When** it is over, **Then** playback ends as at the end of a video, and the picture is back with both buttons.
6. **Given** marked points that play, **When** the next part begins, **Then** its entry among the key points is highlighted and says "Now playing",
   and a page that follows shows it. The entry after a finished part is not highlighted in between.
7. **Given** a gist without marked points, such as a Watch or a Skip, **When** I open it, **Then** there is only "Play video".
8. **Given** a gist with one marked point, **Then** the button says "Play the marked point".
9. **Given** a marked part that contains no filler, **When** it plays, **Then** it goes on to the next entry among the key points; **Given** one in
   which filler begins before that, **Then** it ends where the filler begins.

---

### User Story 2 - Change my mind while it plays (Priority: P1)

The second marked point turns out to be better than I thought, and I want to see what comes after it. I press "Whole video", and the video goes on
without a break and does not jump any more. Another time I have started the whole video, lose patience, and press "Marked points". And when I have
understood a part before it is over, I press "Next".

**Why this priority**: Without it, a video that jumps by itself would take me away from what I want to see. It belongs to the first story and is of
no use without it.

**Independent Test**: Start the marked points, press "Whole video" in the first part and let it run past its end. Then press "Marked points" between
two parts, then the time of an unmarked key point. The video is loaded once, and Winnow never moves it away from what was pressed last.

**Acceptance Scenarios**:

1. **Given** marked points that play, **Then** I see at the player that only they play, and which one it is: "Marked point 2 of 3".
2. **Given** marked points that play, **When** I press "Whole video", **Then** the video goes on from the same moment without a break, and goes on
   past the end of the part.
3. **Given** the whole video plays and is inside a marked part, **When** I press "Marked points", **Then** it goes on from the same moment, and moves
   to the next part when this one is over.
4. **Given** the whole video plays and is outside the marked parts, **When** I press "Marked points", **Then** the next marked part begins, or the
   first one if there is none after this moment.
5. **Given** marked points that play, **When** I press the time of another marked point, **Then** that one plays, and then the ones after it.
6. **Given** marked points that play, **When** I press a time outside the marked parts, or move the video there with the player's own controls,
   **Then** it plays there, the whole video is chosen from then on, and I can see that.
7. **Given** a paused video, **When** I switch, **Then** it stays paused, unless it has to go to another part.
8. **Given** either way of playing, **When** the layout changes or the device is turned, **Then** nothing about it changes.
9. **Given** marked points that play, **When** I press "Next", **Then** the next marked part begins at once. **When** the last one plays, **Then**
   there is nothing for "Next" to do, and I can see that.
10. **Given** the video is more than 3 seconds after the beginning of a marked part, **When** I press "Previous", **Then** the part begins again.
    **When** I press it once more right away, **Then** the marked part before it begins.
11. **Given** the whole video is chosen, **Then** there is no "Previous" and no "Next".

---

### User Story 3 - See where the good parts are (Priority: P2)

Under the video is a thin strip that stands for its whole length. I see at a glance that the marked parts are close together in the second half, and
where the video is now. I press one of them, and it plays from there.

**Why this priority**: The list of key points tells what is said, but not where in the video it is and how much of it the marked parts are. The first
two stories work without it.

**Independent Test**: With a gist of ten key points, three of them marked, compare the strip at 360, 800, 1440 and 3440 px with the times in the list,
play through two key points, and press the strip at the third marked part.

**Acceptance Scenarios**:

1. **Given** a finished gist, **When** I open it, **Then** the strip under the video shows every entry of the key points at its place, and each marked
   part as long as it is.
2. **Given** a video that plays, **When** another entry becomes the current one, **Then** it is the current one on the strip too.
3. **Given** the strip, **When** I press a marked part, **Then** that part plays from its beginning. **When** I press it anywhere else, **Then** the
   video plays from the nearest entry, and what FR-009 says about pressing a time holds.
4. **Given** a gist without marked points, **Then** the strip shows its key points.
5. **Given** a phone with the docked player, **Then** the strip is docked with it, and at least a third of the height is still left for the text.

---

### User Story 4 - Read along in the transcript (Priority: P2)

While the video plays, the line that is being spoken is highlighted in the transcript, and the transcript moves along. When I scroll up in it to read
something again, it stays there until I press "Back to now".

**Why this priority**: The transcript stands beside the key points on every larger screen, and is the only part that does not know where the video is.
It is of use with the whole video as well as with the marked points, and neither needs it.

**Independent Test**: At 1440 px, start a key point in the middle of a video. The transcript is at that line and goes along for a minute. Scroll it to
its beginning, wait, and press its "Back to now". The gist does not move at any time because of the transcript. Then the same on a phone with the
transcript opened.

**Acceptance Scenarios**:

1. **Given** a video that plays, **When** the next line of the transcript is spoken, **Then** that one is highlighted, and the one before it no longer
   is.
2. **Given** a transcript in a column of its own, **When** I start the video or press a time, **Then** the transcript goes to the line of that moment.
3. **Given** the current line is in sight, **When** the video goes on, **Then** the transcript moves along, so that I can always read what comes next.
4. **Given** I have scrolled the transcript so that the current line is out of sight, **When** the video goes on, **Then** the transcript stays where
   it is, and has its own "Back to now".
5. **Given** a phone on which I read the opened transcript, **When** the video goes on, **Then** the page moves along with the transcript, and not
   back to the key points.
6. **Given** a phone on which I read the key points, **When** the video goes on, **Then** the page follows them as today, whether the transcript is
   open or not.
7. **Given** a line that "In transcript" led to, **When** another line is being spoken, **Then** I can tell the two apart.

### Edge Cases

- Two marked points have the same time: they are one part, and count once.
- The last marked part has nothing after it: it ends with the video.
- The marked parts are nearly the whole video: the button is there all the same, and its minutes say so.
- "Next" is pressed several times quickly: each press counts, and the last one says where the video goes.
- Winnow does not know how long the video is: the button is there, without minutes if the last part ends with the video. There is no strip.
- A gist from before Winnow listed what watching adds: no filler is known, so its parts end at the next entry.
- The owner's own verdict is not Skim, but the suggestion is: the marks are there, and so is the button. If the owner says Skim to a suggestion that
  is not one, there are no marks.
- A new suggestion or a reprocessed gist brings other marks while marked points play: from then on the new ones count. If the video is in none of
  their parts, or there are none any more, it goes on as the whole video.
- The owner moves the video past the end of a part with the player's own controls: that is a moment they chose (FR-009), not the end of the part.
- The player says a little late where it is, or the page is in the background and learns it late: Winnow moves on as soon as it knows, and does not
  take the delay for a choice of the owner.
- The video plays at another speed: a part ends at the same moment of the video. The minutes on the button are those at normal speed.
- The internet connection stalls at the end of a part: the next one begins when YouTube can play it.
- An advertisement runs before or within a part: the part is not over because of it, and goes on afterwards. What the player says during an
  advertisement is not known yet (006, validation).
- The browser wants a press in the player before it plays (006 FR-024): it then begins with the first marked part.
- YouTube refuses the video: the message is that of 006, with "Watch on YouTube" at the first marked point. Neither play button is offered afterwards.
- The player fails while marked points play, and I press "Try again": it goes on where it was, still with the marked points only.
- "Watch on YouTube" while marked points play leads to the moment that is playing. YouTube then plays the whole video.
- Many entries are close together on the strip of a phone: each can still be seen, and the times in the list are the way to press exactly one.
- The captions pause, for example during music: the last spoken line stays the current one.
- A transcript of several hours: following it must not make the page slow.
- The address of a moment (`#t…`) is opened while nothing plays: the transcript goes there, as today, and nothing is highlighted as playing.

## Requirements *(mandatory)*

### Functional Requirements

**Playing the marked points**

- **FR-001**: A finished gist with at least one marked point MUST offer to play only the marked points, wherever it offers "Play video": before a
  video is started, in every layout. A gist without marked points MUST NOT show anything about it.
- **FR-002**: The button MUST say how many marked points there are and how long their parts take together at normal speed, in whole minutes, or "under
  1 min". Where there is little room, "Play the" may be left out for the eye, but not for a screen reader. "Play video" MUST stay the first of the
  two.
- **FR-003**: Pressing it MUST play the marked parts one after the other, in the order of the video, and move on without a press. What lies between
  them MUST be left out. Marked points MUST count the same whether they are key points or parts of what watching adds.
- **FR-004**: A marked part begins at the time of its marked point. It ends at the first of these that comes after it: the next key point, the next
  marked point, the beginning of a part of what watching adds that is filler, or the end of the video.
- **FR-005**: A part MUST NOT be left more than half a second before its end, nor more than 1 second after it. When the video plays at another speed,
  this second is one of the clock. When the next part begins at that very moment, the video MUST go on without a jump.
- **FR-006**: After the last marked part, playback MUST end as at the end of a video (006 FR-009): the player closes, and the picture is back with
  both buttons. The video MUST NOT stay paused there, nor play on.
- **FR-007**: The end of a marked part, while only the marked points play, is the only occasion on which Winnow MAY move a video by itself.

**Whole video or marked points**

- **FR-008**: While a video with marked points is open, the owner MUST see at the player whether the whole video or only the marked points play, and
  MUST be able to switch with one press. While only the marked points play, it MUST say which of them it is, such as "Marked point 2 of 3". Where
  there is little room, "2 of 3" is enough to see, as long as a screen reader gets all of it.
- **FR-009**: What the owner chooses MUST count over what Winnow would do. While only the marked points play, a press of a time inside a marked part,
  or moving the video there, MUST play from that moment and keep the marked points. A press of a time outside of them, or moving the video there, MUST
  play from that moment and switch to the whole video.
- **FR-010**: Switching to the whole video MUST NOT interrupt or move it. Switching to the marked points MUST NOT either while the video is inside a
  marked part. Otherwise the video MUST go to the next marked part, or to the first when none comes after that moment, and play.
- **FR-011**: "Play video", and a time that is pressed while no video is open, MUST play the whole video, as today. The choice MUST NOT be kept for
  another gist or for the next time.
- **FR-012**: Switching and moving on MUST NOT load the video again. A change of the layout, turning the device, or "Try again" MUST NOT change the
  choice.
- **FR-012a**: While only the marked points play, playing or paused, there MUST be "Previous" and "Next" at the player, each at least 44 × 44 px.
  "Next" MUST play the next marked part from its beginning. "Previous" MUST play the current part from its beginning, or the one before it when the
  video is at most 3 seconds after the beginning of the current one, no matter how it got there; in the first part it always means the beginning of
  that. In the last part "Next" MUST stay in its place, do nothing, and be recognisable as not available. While the whole video is chosen, both MUST
  NOT be shown.

**The strip**

- **FR-013**: Under the video, in every layout and before and while it plays, a strip MUST show the length of the video with each entry of the key
  points at its place, and each marked part with its length. It MUST NOT cover any part of the player (006 FR-015). There is no strip when Winnow does
  not know how long the video is. On a phone whose window is lower than 500 px, or lower than 333 px on its side, the strip MAY be left out while the
  player is open, because the room for the text comes first.
- **FR-014**: The current entry MUST be recognisable on the strip while a video is open, and MUST be the same as in the list. Marked parts and the
  current entry MUST differ from the rest by their shape or size as well, and not by colour alone.
- **FR-015**: Pressing a marked part on the strip MUST play that part from its beginning. Pressing it anywhere else MUST play from the entry that is
  nearest to that place. Both count as if the time had been pressed. The area that can be pressed MUST be at least 24 px high.
- **FR-016**: What the strip shows and does MUST also be there for the keyboard and for a screen reader. The times and words of the key points do
  that, so the strip MUST NOT add a stop for the keyboard for each entry, nor have its entries read out a second time.
- **FR-017**: The strip, the switch, "Previous", "Next" and the second button MUST NOT move the gist, the list or the transcript when a video starts,
  ends or is switched, in the layouts in which the video has a place of its own. On a phone, 006 FR-012 to FR-015 hold for the docked player with its
  strip.

**Following**

- **FR-018**: The highlight and the following of 006 (FR-017 to FR-022) MUST work in the same way while only the marked points play. An entry that the
  video only touches at the end of a part MUST NOT become the current one.
- **FR-019**: While a video is open, the line of the transcript that is being spoken MUST be highlighted: the last one whose time has passed. It MUST
  be right within a second, playing or paused, and also after the owner has moved the video. Before the first line there is none.
- **FR-020**: The highlight of a line MUST use the colours for "now", and MUST NOT rely on colour alone. It MUST be possible to tell it from the mark
  of a line that a key point led to, also when both are on one line. A screen reader MUST be able to find it. A change of it MUST NOT be read out by
  itself.
- **FR-021**: In a column of its own, the transcript MUST go to the line of the moment when the owner starts a video or sends it somewhere with a
  time, the strip, "Previous", "Next" or the switch. From then on it follows as long as at least a part of the current line is in sight. A transcript
  that follows MUST always show at least the three lines after the current one, if there are so many. It MUST NOT move with every line, because moving
  text is hard to read. In a window too low for four lines under the video, the current one MUST stand at the top, with as many after it as fit.
- **FR-022**: When the owner scrolls the current line out of sight, the transcript MUST stop following, and its column MUST have a "Back to now" of
  its own, which works like that of the key points. The gist and the transcript MUST follow or stand still independently of each other.
- **FR-023**: On a phone, where the transcript is a part of the gist's page, the page MUST follow the one of the two whose current entry is in sight,
  and the key points if both are. This is decided when the video starts and when the owner scrolls, or opens or closes the transcript. It MUST NOT
  change because the video goes on or is sent somewhere: a page that follows goes along with "Next" and a pressed time as well. Starting a video MUST
  NOT open the transcript, nor move the page to it. There MUST be only one "Back to now", only while neither is in sight. It leads to the one that was
  followed last, or to the key point if none was.

**Everything else**

- **FR-024**: A new suggestion or a reprocessed gist MUST change the button, the strip and the choice at once. A video that plays MUST NOT be moved by
  it. If it is then in no marked part, the whole video MUST be chosen.
- **FR-025**: What counts towards the watched mark (006 FR-027) MUST be the same in both ways of playing. Winnow MUST NOT store which way was chosen,
  or which parts were played.
- **FR-026**: Every new function MUST be usable with the keyboard alone and with a screen reader, and MUST meet WCAG 2.2, level AA, in light and dark
  (004 FR-032). When Winnow moves on to the next part, that MUST NOT be read out, because it would speak over the video, and MUST NOT move the focus.
- **FR-027**: Everything that the interface needs for this MUST come from the documented HTTP API (004 FR-034).
- **FR-028**: Winnow MUST NOT show anything for what later specs bring (004 FR-003): resume positions, previous and next gist, keyboard shortcuts,
  settings.
  *Since [spec 008](../008-add-from-youtube/spec.md) the settings also say how to add videos straight from YouTube (008 FR-019).*
- **FR-029**: Tests, examples and screenshots MUST use invented gists or freely licensed videos that were not chosen from a real person's copy
  (constitution, Principle VI). The default tests MUST NOT need YouTube.

### Key Entities

This feature stores nothing new. It uses what a gist and its suggestion already have:

- **Marked point**: a key point, or a part of what watching adds that is substance, which the suggestion calls worth jumping to (003 FR-015). Only a
  Skim has them, and always at least one.
- **Marked part**: from the time of a marked point to its end (FR-004). It follows from the gist and is not stored.
- **Way of playing**: the whole video, or only the marked points. Known only while a video is open.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: One press plays all marked parts of a gist, from the first to the last, on a phone and on a large screen. Today it takes one press for
  each part, and the owner has to notice where each one ends. A press that the browser asks for does not count.
- **SC-002**: Between two parts, less than 1 second of what lies between them is played. The next part plays within 1 second, or within 3 when YouTube
  has to load it first, as in 006 SC-002.
- **SC-003**: The minutes on the button are at most 1 minute away from the time that the parts really take at normal speed, loading not counted.
- **SC-004**: In a trial of all ways to start, switch, press and move, Winnow never moves a video away from a moment that the owner chose, before the
  end of a marked part that they chose to play.
- **SC-005**: The strip and the list show the same current entry at every moment, and a marked part stands on the strip at most 1% of its width away
  from where it is in the video.
- **SC-006**: While a video plays, the right line of the transcript is highlighted, at most 1 second later than its time, and what comes next can be
  read without scrolling. This also holds for a transcript of three hours, and a press is then answered at most 0.1 seconds later than while no video
  is open.
- **SC-007**: A gist without marked points has no new control except the strip and the transcript's "Back to now".
- **SC-008**: The automated accessibility check finds nothing on a gist whose marked points play, are paused or have ended, in light and dark.

## Assumptions

**Decided without asking, and easy to change now**

- **A part also ends where filler begins** (FR-004). The design research ends it at the next key point only. In 39 gists that earlier evaluations had
  made of eight public videos, a key point's part would then last a minute and a half in the middle, and in 29% of them filler came first: greetings,
  promotion, small talk. Ending there makes the middle one about 20 seconds shorter. Substance that is not marked does not end a part, because it
  often carries the point on.
- **There is no longest part.** One in ten of those would last more than five minutes. The button says how long everything takes, and "Next"
  goes on.
- **The strip is also there before anything plays**, so that it helps to decide whether to play, and nothing moves when the video starts.
- **The strip is one thing to press, not one for each entry.** On a phone, ten entries on 360 px would be too close together for a finger.
- **Following the transcript is part of this spec**, as a story of its own that nothing else depends on. The owner asked for it on the same day. If
  the rest shall come sooner, it can be left out.

**From the inputs**

- Of the design research's row of buttons, only "Previous" and "Next" come, and only for the marked points (FR-012a). 10 seconds back and forward,
  speed, and previous and next for every key point stay out (006, Assumptions). The strip, the times and the player's own controls do that.
- The phone's watch view stays out, and with it its list of the marked points only. On a phone, the docked player gets the switch and the strip.
- Which points are marked, and how many, is decided by the suggestion (spec 003), and nothing about that changes.
- Playing goes through YouTube's embedded player, with what 006 found out about it.
- One owner and one copy, as in every spec before.

**What this changes in earlier specs** (to be noted there when it is built)

- 006 FR-003 (what stands with the picture), by FR-001; 006 FR-011 and US1-S3 (starting or changing the video does not move the transcript), by
  FR-021; 006 FR-022 (following does not move the transcript), by FR-021 to FR-023; 006 FR-020 and FR-021 ("Back to now" on a phone), by FR-023;
  006 FR-037 (nothing for marked points and a strip), by this spec as a whole.

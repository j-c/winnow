# Feature Specification: Play Videos Inside Winnow

**Feature Branch**: `006-video-player`

**Created**: 2026-12-27

**Status**: Implemented (2026-12-28), released as v0.6.0; what was tried, and what is not settled, is in
[checklists/validation.md](./checklists/validation.md)

**Input**: User description: "Play videos inside Winnow. The owner reads a gist and plays the video in Winnow instead of opening a YouTube tab for
every gist. In scope: the embedded YouTube player in the place that spec 004 reserved for it, loaded only once the owner presses play; the time of
every key point starts playback from there; following along, with the current key point highlighted, marked 'Now playing' and kept in view, and
'Back to now' after scrolling away; on a phone a docked player only; playback that goes on when the device is turned or the layout changes; 'Watch
on YouTube' at the right moment when a video cannot be embedded; the watched mark after more than 3 seconds of playback, configurable. Out of
scope, for later specs: playing only the marked points, marker strip, readable transcript in paragraphs, resume positions, previous and next gist,
keyboard shortcuts, settings screen, archived copies, key point pictures, the phone's full-screen watch view. The buttons 'Suggest again',
'Reprocess' and 'Delete' stay as they are." The design comes from [docs/design/interface-redesign](../../docs/design/interface-redesign/README.md)
("the design research" below).

## Clarifications

### Session 2026-12-27

- Q: What does a phone get: only a docked player, or the full-screen watch view with tabs of the design research as well? → A: Only the docked
  player. Whether the watch view is still wanted shows with use.
- Q: May the player be embedded in the way that stores less about the viewer, although YouTube then probably does not recognise a signed-in viewer
  (advertisements also for subscribers without them, nothing in YouTube's own history)? → A: Yes. The archived copies of a later spec, which Winnow
  plays itself, address this too.
- Q: Safari does not let a new player start with sound from a press outside it, so the first press only brings the player, and a second one in the
  player starts it. Is that acceptable? → A: Yes, as long as it is only Safari.

- Q: YouTube's policies forbid undocumented interfaces, and the way to control the player without YouTube's script is one. Should Winnow load the
  script, which could then read and change its page, or put it on a second address? → A: Neither. Winnow keeps speaking to the player directly, and
  YouTube's code stays out of its page (FR-032).
- Q: May a time take longer than 1 second in an open player when YouTube has to load that part first? → A: Yes, 3 seconds. That is not in Winnow's
  hands.

### Session 2026-12-28

- Q: YouTube has refused a video here, and I close that message. What does the picture offer then? → A: Only "Watch on YouTube". "Play video" would
  be refused again.

## User Scenarios & Testing *(mandatory)*

The stories can be built and tested one at a time. They are released together, because a player without the way to YouTube or without the watched
mark would do less than today's links.

### User Story 1 - Play a key point without leaving the gist (Priority: P1)

I read a gist on my computer and one key point interests me. I press its time, and the video plays from that moment, right beside the text. I press
another time and it jumps there. I go on to the next gist and do the same. At the end I have looked into three videos and still have one tab.

**Why this priority**: This is what the feature is for. Today each time opens another tab, and I lose my place in Winnow.

**Independent Test**: At 800, 1440 and 3440 px, open three gists one after the other and play a key point of each. No tab is opened, each video
starts at the moment that was pressed, and the gist, the list and the transcript stay where they were.

**Acceptance Scenarios**:

1. **Given** a finished gist, **When** I open it, **Then** the video's picture stands in its place with "Play video" and "Watch on YouTube", nothing
   plays, and nothing of the player has been loaded.
2. **Given** the picture, **When** I press "Play video", **Then** the player takes the picture's place and plays from the beginning, and nothing
   around it moves.
3. **Given** a gist, **When** I press the time of a key point, or of a part of what watching adds that stands among them, **Then** the video plays
   from that moment in Winnow and no tab opens.
4. **Given** a video that plays, is paused or was moved with the player's own controls, **When** I press another time, **Then** the same player
   goes to that moment and plays, without being loaded again.
5. **Given** a video that plays, **When** I choose another gist in the list, **Then** playback ends, and the other gist shows its own picture and
   does not start by itself.
6. **Given** a time in the gist, **When** I open it with the middle button or from the browser's own menu, **Then** the video opens on YouTube at that
   moment, as today.
7. **Given** a video that has ended, **When** its last second is over, **Then** the picture is back with "Play video".
8. **Given** a video that waits for its gist or whose gist failed, **When** I open it, **Then** I can play it all the same.

---

### User Story 2 - Play on my phone and keep reading (Priority: P1)

On my phone I press the time of a key point. The player appears at the top of the screen and stays there while I scroll through the key points
below it. When I have seen enough I close it, and I am where I was in the gist.

**Why this priority**: The phone is where Winnow is used first, and one tab for every key point is the most trouble there. A gist without this
would be better on a computer than on a phone.

**Independent Test**: On a screen 360 px wide, scroll to the fourth key point, press its time, scroll to the end of the gist and back, press another
time, and close the player. The player is whole and in sight all the time, and the text is at the same place after closing.

**Acceptance Scenarios**:

1. **Given** a gist on a phone, **When** nothing has been played, **Then** the picture stands where it stands today, and nothing is docked.
2. **Given** I have scrolled to a key point, **When** I press its time, **Then** the player appears at the top of the screen, under the bar, over the
   whole width, and the key point that I pressed can still be read below it.
3. **Given** the docked player, **When** I scroll, **Then** it stays in sight, and the text runs below it and not behind or over it.
4. **Given** the docked player, **When** I pause the video, **Then** the player stays, so that I can read and then go on.
5. **Given** the docked player, **When** I press "Close player", **Then** playback ends, the player is gone, the picture is back in its place, and
   what I was reading has not moved.
6. **Given** a phone, **When** the video starts, **Then** it plays in its place and does not fill the screen by itself; the player's own button for
   full screen works.

---

### User Story 3 - See which key point is playing (Priority: P1)

I let the video run. When it comes to the next key point, that one is highlighted and says "Now playing", and the page moves along so that I see
it. When I scroll up to read something, the page stops moving. "Back to now" brings me back.

**Why this priority**: Without it I hear a voice and have to compare times to know which of the key points it is about. It needs a player, so it
comes after the first two.

**Independent Test**: With a gist of ten key points, start the third and let the video run into the fourth and fifth. Then scroll to the top while
it runs into the sixth, and press "Back to now".

**Acceptance Scenarios**:

1. **Given** a video that plays, **When** it reaches the time of the next key point, **Then** that one is highlighted with the words "Now playing",
   and the one before it no longer is.
2. **Given** the current key point is in sight, **When** the next one becomes current, **Then** the page moves just enough that the whole of it can
   be read.
3. **Given** I have scrolled so that the current key point is out of sight, **When** the next one becomes current, **Then** the page does not move,
   and "Back to now" shows the time of the current one.
4. **Given** "Back to now", **When** I press it, or scroll to the current key point myself, **Then** the button is gone and the page follows again.
5. **Given** I read the TL;DR, **When** I press "Play video" and the first key point becomes current further down, **Then** the page does not move,
   and "Back to now" is there.
6. **Given** a video that is before its first key point, **Then** none is highlighted and there is no "Back to now".
7. **Given** a video that plays, **When** I move it with the player's own controls, **Then** the highlight goes to the key point of the new moment.
8. **Given** a paused video, **Then** the current key point stays highlighted and says "Paused"; **When** the player is closed or the video has
   ended, **Then** none is highlighted.
9. **Given** a marked part of what watching adds among the key points, **When** the video reaches it, **Then** it is the current one like any key point.

---

### User Story 4 - Turn the device while it plays (Priority: P2)

I turn my tablet, or make the window narrower, and the video simply goes on.

**Why this priority**: The layouts change with the width of the window. If the video began anew each time, turning a tablet would lose the moment.

**Independent Test**: Play a video and change the window through all four layouts and back. The position only ever goes forward, and the video is
loaded once.

**Acceptance Scenarios**:

1. **Given** a video that plays, **When** the layout changes from any of the four to any other, **Then** it goes on from the same moment without being
   loaded again, in the player's place of the new layout.
2. **Given** a paused video, **When** the layout changes, **Then** it stays paused at the same moment.
3. **Given** a video that plays on a phone, **When** I turn the phone on its side, **Then** the whole player is in sight beside the text, the key
   points can be read and scrolled, and playback goes on.
4. **Given** a page that follows the current key point, **When** the layout changes, **Then** the current key point is in sight and the page still
   follows.

---

### User Story 5 - A video that cannot be played here (Priority: P2)

Some makers do not allow their videos on other sites, and some videos are gone. Winnow says that it cannot play it, and one press takes me to YouTube
at the moment that I wanted.

**Why this priority**: These videos would otherwise be worse off than today, where every time leads to YouTube.

**Independent Test**: With a video whose maker does not allow embedding, press the time of a key point, and get from the message to YouTube at that
moment with one press.

**Acceptance Scenarios**:

1. **Given** a video that may not be embedded, **When** I press the time of a key point, **Then** the player's place says that it cannot be played
   here, with "Watch on YouTube" that leads to that moment.
2. **Given** that message, **When** I press another time in the same gist, **Then** it opens on YouTube at that moment at once, as today.
3. **Given** a video that is private or was removed, **When** I press play, **Then** I get the same message, and the gist stays as it is.
4. **Given** YouTube cannot be reached or its player is blocked in my browser, **When** I press play, **Then** after 10 seconds at most a message says
   so, with "Try again" and "Watch on YouTube".

---

### User Story 6 - Playing counts as watching (Priority: P2)

When I have really played something, Winnow marks the video as watched by itself, so that my rating counts for more. A press by mistake does not
count.

**Why this priority**: What I watch in Winnow would otherwise count for less than what I open on YouTube, and Winnow would learn less from it.

**Independent Test**: Play an unwatched video for 2 seconds and close it: no mark. Play it for 4 seconds: the mark is there, also in the list of
ratings of an already rated video.

**Acceptance Scenarios**:

1. **Given** a video without the mark, **When** it has played for more than 3 seconds, **Then** it is marked as watched, without a word or a question.
2. **Given** a video without the mark, **When** I close or leave it after 3 seconds of playback or less, **Then** it has no mark.
3. **Given** a video that loads, is paused, or is moved forward by a minute, **When** time passes in this way, **Then** it does not count as playback.
4. **Given** a video without the mark, **When** I press "Watch on YouTube" or open a time on YouTube, **Then** it is marked at once, as today.
5. **Given** a copy whose deployer has set another number of seconds, **When** a video plays, **Then** that number counts.
6. **Given** a rated gist whose suggestion was made earlier, **When** the mark is set, **Then** the suggestion and the rating stay as they are.

### Edge Cases

- The browser does not let a video start with sound from a press outside the player: the player is there at the right moment, and one press in it
  starts it. A short hint beside the player says so, as soon as the browser reports it or when nothing plays after a few seconds. Safari does this.
- Two key points have the same time: the last of them is the current one.
- A time is pressed twice quickly, or two times one after the other: the last one pressed counts, and there is one player.
- Another gist is chosen before the player has loaded: nothing starts to play afterwards.
- An advertisement of YouTube runs before the video: it does not count as playback, and no key point is current while it runs.
- YouTube is opened while the video plays in Winnow: the player pauses, so that not two of them speak.
- The gist is reprocessed while its video plays: playback goes on, and the current one is found among the new key points.
- The gist is deleted while its video plays: playback ends with it. When it was deleted elsewhere, playback goes on until I leave the gist.
- A gist without key points: the video plays, and there is nothing to highlight or to go back to.
- The address of a moment (`#t…`) is opened: the transcript goes there as today, and nothing plays.
- The narrowest tablet layout, and a page zoomed to 400%, leave less than 200 px of height for a 16:9 player. YouTube's rule asks for 200 × 200, so
  the player is higher than 16:9 there.
- A window is so low that the docked player would leave less than a third of its height for text, for example at 400% zoom: FR-014 says where the
  player stands.
- A page goes to the background or the phone is locked: whether the sound goes on is up to the browser and YouTube. On return the highlight is right
  at once.
- Winnow has no connection but YouTube has: the video goes on. The watched mark cannot be saved, which is shown as today.
- The session ends while a video plays: what 004 FR-031 says holds, and going to the sign-in ends playback.
- YouTube shows proposals for other videos in the paused player: they are part of the player and stay there.
- The transcript still marks the line that a key point led to. That mark says nothing about what plays, so it must be possible to tell it from "Now
  playing".
- Two windows play a video each: they do not know of each other.
- The owner's browser or system asks for less motion: the page goes to the current key point without sliding.

## Requirements *(mandatory)*

### Functional Requirements

**Playing**

- **FR-001**: The owner MUST be able to play a video inside Winnow, in every layout, without a tab being opened and without leaving the gist. This
  holds for every item that has a video's place today, also without a finished gist.
- **FR-002**: Nothing MUST play by itself: not when a gist is opened, not when another one is chosen, and not when a video has ended.
- **FR-003**: Until the owner starts a video, its picture MUST stand in its place with "Play video" and "Watch on YouTube". "Play video" starts at the
  beginning. *Since [spec 007](../007-marked-points/spec.md) a gist with marked points has a second button, which plays only those.*
- **FR-004**: The time of every key point MUST start playback at that moment, and so MUST every other time in a gist: in the marked parts among the
  key points, in "What watching adds", and in the transcript. The name of each such control MUST say that it plays, and from when.
- **FR-005**: Every time MUST stay an ordinary link to that moment on YouTube for whoever opens it in another way than by a press, a tap or Enter,
  such as the middle button, a modifier key or the browser's own menu.
- **FR-006**: While a video is open, pressing a time MUST move the same player there and play. The video MUST NOT be loaded again.
- **FR-007**: There MUST be at most one player in a window. Leaving the gist, for another gist or for another page, MUST end playback.
- **FR-008**: "Watch on YouTube" MUST be reachable for every video at all times, also while it plays. It then leads to the moment that is playing, and
  the player in Winnow MUST pause.
- **FR-009**: When a video has ended, the player MUST make room for the picture again. YouTube's proposals for other videos MUST NOT stay on the
  page after it.
- **FR-010**: The player MUST keep its own controls, for volume, captions, speed, quality and full screen. Winnow MUST NOT add controls for these.

**The player's place**

- **FR-011**: In the tablet layout and up, the player MUST stand in the video's place that spec 004 reserved (004 FR-013). A phone on its side is
  still a phone there (004 FR-010). Starting, ending and changing the video MUST NOT move the gist, the list or the transcript. *Since
  [spec 007](../007-marked-points/spec.md) the transcript goes to the line of the moment when the video is started or sent there (007 FR-021).*
- **FR-012**: On a phone, an open player MUST be docked: under the bar, over the whole width, or as wide as leaves a third of the height for the text,
  and in sight while the gist is scrolled, playing or paused, until the owner closes it, leaves the gist, or the video has ended. "Close player" MUST
  be at least 44 × 44 px.
- **FR-013**: When the docked player opens, is closed, or goes away at the end of the video, the owner's place MUST NOT be lost: the line that was
  read stays in sight, and a key point whose time was pressed can be read as a whole below the player, if it fits.
- **FR-014**: On a phone on its side, the player MUST stand beside the text, both in sight. Where a window is too narrow for that, and too low for a
  docked player with a third of the height left for text, the player MUST stand at the top of the gist and scroll with the text. There, pressing a
  time or "Play video" MUST first bring the player into sight, because YouTube allows a start only when more than half of the player can be seen.
- **FR-015**: Nothing MUST cover any part of the player, except a question or the opened list of the tablet layout for as long as the owner has it
  open. The player MUST NOT be smaller than 200 × 200 px in any layout. Both come from YouTube's rules, which the design research lists.
- **FR-016**: A change of the layout, turning the device and changing the size of the window MUST NOT load the video again, start it, stop it or move
  it to another moment.

**Following along**

- **FR-017**: While a video is open, the current key point MUST be highlighted. It is the last entry of the key points, marked parts of what watching
  adds included, whose time has passed. Before the first one there is none. An entry may become current up to half a second early, because a
  player can stop just before the time that was asked for.
- **FR-018**: The highlight MUST use the colours that the Highlighter scheme has for "now", and MUST NOT rely on colour alone: the entry says "Now
  playing", or "Paused" while the video is paused. It MUST be right within a second, also after the owner has moved the video with the player's own
  controls.
- **FR-019**: The page follows as long as at least a part of the current key point is in sight. When another one then becomes current, Winnow MUST
  move the page so that the whole of it is in sight, or its beginning if it does not fit. When the first one becomes current out of sight, the page
  does not follow yet. The video MUST NOT move the page in any other way. What the owner does may: opening and closing the player (FR-013, FR-014),
  "Back to now" (FR-020), and a change of the layout, after which a page that follows shows the current key point.
- **FR-020**: When the owner scrolls the current key point out of sight, the page MUST stop following, and "Back to now" MUST appear with the time of
  the current key point. Pressing it, or scrolling back, MUST make the page follow again. The page MUST NOT move by itself while it does not follow.
  *Since [spec 007](../007-marked-points/spec.md) the page of a phone can follow the transcript instead (007 FR-023).*
- **FR-021**: "Back to now" MUST be in sight wherever the owner is in the gist. It MUST NOT cover the player, and MUST be there only while there is a
  current key point that is out of sight. *Since [spec 007](../007-marked-points/spec.md) a transcript in a column of its own has one too, and
  on a phone it is there only while neither the key point nor the line is in sight.*
- **FR-022**: Following MUST NOT move the list, the transcript or the focus. *Since [spec 007](../007-marked-points/spec.md) the transcript follows by
  itself (007 FR-021, FR-022).*

**When it cannot be played here**

- **FR-023**: When a video cannot be played in Winnow, the player's place MUST say so in plain words and offer "Watch on YouTube" at the moment that was
  asked for. It MUST tell apart that YouTube refuses the video here, and that the player could not be loaded or failed; the second also offers "Try
  again". It MUST NOT claim to know whether a refused video is blocked by its maker or gone, because YouTube's answer does not tell reliably.
- **FR-024**: Winnow MUST NOT wait longer than 10 seconds for the player before it says so. When the player is there but does not start, a hint MUST
  say that it needs a press in the player.
- **FR-025**: Once YouTube has refused a video in Winnow, the times of its gist MUST lead to YouTube directly until the gist is left. When the message
  is closed, the picture MUST come back with "Watch on YouTube" and without "Play video".
- **FR-026**: A video that cannot be played MUST NOT change anything about its gist, its rating or its place in the library.

**The watched mark**

- **FR-027**: Playing in Winnow MUST set the watched mark after more than 3 seconds of playback, and not before (003 FR-005a). Only time in which the
  video itself plays counts, added up while the player is open. Loading, pauses, advertisements and jumps do not count.
- **FR-028**: The number of seconds MUST be configurable by the deployer and documented with the other settings. A value that makes no sense MUST stop
  the start with a message that names the setting, as for the other settings.
- **FR-029**: Opening the video on YouTube MUST set the mark at once, as today. A mark that could not be saved MUST be shown and tried again as today.
- **FR-030**: The mark MUST have the same effect whichever way it was set, and this feature MUST NOT store how much of a video was played, or when.

**What is loaded from YouTube**

- **FR-031**: Winnow MUST NOT load anything of YouTube's player, or tell YouTube which gist is open, before the owner starts a video. Only the
  pictures are loaded before that, as today. This changes 004 FR-007, which allows only the pictures.
- **FR-032**: Where YouTube offers a way of embedding that stores less about the viewer, Winnow MUST use it. The player MUST NOT be able to read or
  change anything of Winnow's page.
- **FR-033**: The documentation MUST say that playing a video connects the browser to YouTube, and what a proxy in front of Winnow has to leave
  alone for the player to work.

**Keyboard, screen readers and API**

- **FR-034**: Every function MUST be usable with the keyboard alone and with a screen reader, and MUST meet WCAG 2.2, level AA, in light and dark (004
  FR-032). The player MUST have a name, and Tab MUST lead into it and out of it. Starting a video from a time MUST leave the focus there.
- **FR-035**: The entry that is current MUST be recognisable for a screen reader. A change of the current key point MUST NOT be read out by itself,
  because it would speak over the video.
- **FR-036**: Everything that the interface needs for this feature and that Winnow knows, such as the number of seconds, MUST come from the documented
  HTTP API (004 FR-034).

**Limits of this feature**

- **FR-037**: Winnow MUST NOT show anything for what later specs bring (004 FR-003): playing only the marked points, a strip of markers, resume
  positions, previous and next. *[Spec 007](../007-marked-points/spec.md) brought the first two.*
- **FR-038**: "Suggest again", "Reprocess" and "Delete" MUST stay where they are and work as they do.
- **FR-039**: Tests, examples and screenshots MUST use invented gists or freely licensed videos that were not chosen from a real person's copy
  (constitution, Principle VI). The default tests MUST NOT need YouTube.

### Key Entities

This feature stores nothing new. It sets the watched mark of an item (spec 003) in one more way. The moment that is playing, whether the page
follows, and that a video could not be played are known only while the gist is open.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Looking into three gists, with one key point played in each, opens no tab, on a phone and on a large screen. Today it opens three.
- **SC-002**: One press of a time is enough to be at that moment of the video: within 5 seconds for the first one on an ordinary home connection. When
  the player is already open, it is within 1 second, or within 3 when YouTube has to load that part of the video first. An advertisement and a second
  press that the browser asks for do not count. The video starts no more than 2 seconds away from the time shown.
- **SC-003**: While a video plays, the right key point is highlighted at every moment, at most 1 second late.
- **SC-004**: Going through all four layouts and back while a video plays loads it once, and never moves it back.
- **SC-005**: On every page, until a video is started, the browser loads nothing but from Winnow and the server of YouTube's pictures.
- **SC-006**: On a screen 360 px wide, opening the docked player from any key point leaves that key point in sight in all cases, and closing it leaves
  the text within one line of where it was.
- **SC-007**: For a video that cannot be embedded, one press leads from the message to YouTube at the moment that was asked for.
- **SC-008**: Of videos played for more than the set number of seconds, all have the watched mark; of those played for less, none.
- **SC-009**: The automated accessibility check finds nothing on a gist whose video plays, is paused or cannot be played, in light and dark.

## Assumptions

**Decided without asking, and easy to change now**

- **Every time in a gist plays in Winnow**, also in the transcript and in "What watching adds". The request names the key points. If the other times
  still opened a tab, two controls that look the same would do different things.
- **Leaving a gist ends its video.** A video that goes on while another gist is open would need a place of its own beside that gist's video. Coming
  back starts at the beginning or at a time; resume positions are a later spec.
- **A paused player stays docked** on a phone. The design research lets it go when paused. Then a pause for reading would take the player away and
  move the text.
- **The page only follows when the current key point is in sight.** "Play video" while reading the TL;DR does not pull the page down.
- **Winnow adds no controls of its own** for back and forward 10 seconds, speed, or the previous and next key point. The design research has a row for
  them. The player has its own controls, and every time is a button.

**From the inputs**

- With embedding that stores less about the viewer (FR-032), YouTube did not recognise a signed-in viewer (tried on 2026-12-27). "Watch on YouTube"
  stays for whoever wants to watch signed in.
- The player is YouTube's own, embedded. Videos that cannot be embedded get no archived copy yet; the design research has that as a later step.
- Winnow does not know in advance whether a video may be embedded, and learns it when it is played. The design research would store it with the gist,
  which existing gists would not have.
- The rules of YouTube are those of 2026-12-03 for embedded players and of 2026-11-06 for developers, read on 2026-12-27.
- The seconds are a setting of the deployer, like the others. A settings screen for the owner is a later spec.
- The rating is not shown a second time at the end of a video. It comes with previous and next gist, if wanted.
- YouTube's real player was tried on 2026-12-27 with a small test page and a freely licensed video: in Edge on a desktop, and in Edge and Safari on a
  real iPad. In Edge, one press started it with sound and in its place, 3.1 to 3.9 seconds after the first press. Safari reported that it does not
  let a new player start by itself, and wanted one press in the player. After that, a press of any time played within 1 second in all three, also
  from a pause. The player was never loaded again: not between docked and beside the text on the desktop, and not when the iPad was turned while it
  played. A video that does not exist was answered like one that may not be embedded (FR-023).
- Safari asked again for each new player. Planning therefore keeps one player and changes its video. On the real iPad, only the first video then needed
  the press.
- On a real Android phone (Edge), a prototype of the docked player played after one press, stayed in place, and was loaded once through six turns.
- **Open: a real iPhone.** The docked player has not been tried on one. The browsers for automated tests play YouTube's
  videos on some runs only, and a desktop browser that imitates another device not at all, so only a real one can show it.

**What this changes in earlier specs** (to be noted there when it is built)

- 004 FR-007 (nothing from other servers), by FR-031; 004 FR-013 (what stands in the video's place), by FR-003 and FR-011; 004 FR-020 (every time
  opens YouTube), by FR-004 and FR-005; 004 User Story 2, scenario 9 (no button for playing).
- 003 FR-005a is met by FR-027 and FR-028.

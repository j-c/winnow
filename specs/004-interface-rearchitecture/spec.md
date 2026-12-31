# Feature Specification: Interface Rearchitecture

**Feature Branch**: `004-interface-rearchitecture`

**Created**: 2026-12-24

**Status**: Draft

**Input**: User description: "Interface rearchitecture: move Winnow's web UI to the target layouts of the redesign, with today's features and no
new ones. Goal: a new foundation that the later features of the redesign can be added to one by one. In scope: everything the UI does today, in
the new design; the four layouts, with the list of gists beside the gist on large screens, and the Highlighter colours in light and dark; a place
for 'what watching adds', which the mockups do not have; all pages are replaced in one release and the old ones deleted. Out of scope, each a
later spec: playing videos inside Winnow, following the current key point, readable transcript paragraphs, archiving, key point pictures,
exporting gists, search, resume positions, papers and articles. The layouts leave room for them, but show nothing unfinished. Timestamps keep
opening YouTube, which marks the video as watched." The design comes from [docs/design/interface-redesign](../../docs/design/interface-redesign/README.md)
("the design research" below).

## Clarifications

### Session 2026-12-24

- Q: The design research has controls that Winnow lacks today and that the list of later specs does not name: previous and next gist, copy link,
  keyboard shortcuts with their overview, and settings for theme, text size and hiding the transcript. Which belong to this feature? → A: None of
  them. Each can come later in a spec of its own.
- Q: What stands in the player's place, from the tablet layout up, until there is a player? → A: The video's picture with "Watch on YouTube",
  which are both on today's gist page, with the open transcript below or beside it.
- Q: What does a large screen show when no gist is chosen? → A: The list, and beside it a short text that invites to choose a gist or paste a link.
  No gist opens by itself.
- Q: What does the list do when a gist is opened from somewhere else and is not in the loaded part of the list? → A: It stays where it is, and the
  gist is marked once the owner scrolls to it. A list that jumps to the gist's place is noted for later, with previous and next gist.
- Q: When are the words that the owner types as a reason saved? → A: Only with a Save button. Agreeing or choosing another verdict is saved at
  once, with the tap. Winnow does not try to save text that was not submitted. This replaces saving the words when the field is left.
- Q: What happens to text that is not saved when the owner leaves the gist or page? → A: Winnow asks first, for every text that can be saved, with
  the choice to stay or to leave without saving. When the tab is closed, the browser asks in its own words.
- Q: Which checks by a person have to be done before the release? → A: None. Automated tests run in the engines of Chrome, Safari and Firefox, and
  the release goes out when they pass. The owner reports afterwards what they notice.
- Q: Does a phone that is held sideways get the tablet layout, because it is then wide enough? → A: No. It keeps the phone layout, with the gist in
  one column at reading width. A prototype showed that this needs only one more rule. Should it cause trouble in use, it is dealt with then.

## User Scenarios & Testing *(mandatory)*

The stories can be built and tested one at a time. They are released together, because all pages are replaced at once (FR-001).

### User Story 1 - Read and judge a gist on my phone (Priority: P1)

I paste a link on my phone, see it being worked on, and open the gist when it is ready. I read it from top to bottom, say whether the suggestion
is right, and open the video at a moment that interests me. All of this works as it did before. It looks like the new design.

**Why this priority**: This is what Winnow is for, and the phone is where the design starts. Every other story builds on this page.

**Independent Test**: On a screen 360 px wide, submit a video, follow it until its gist is there, rate it, open a key point on YouTube, and
delete it again, without reloading a page or scrolling sideways.

**Acceptance Scenarios**:

1. **Given** the library, **When** I submit a link to a new video, **Then** it appears at the top with its picture and its status, the field is
   empty for the next link, and the status changes by itself until the gist and its suggestion are there.
2. **Given** a finished gist, **When** I open it, **Then** I see, in this order: title and source line, TL;DR, the suggestion with its reason and
   who the video is for, my rating, the key points, what watching adds, the notes on missing parts and captions, what the suggestion was based
   on, and the transcript. *Since [spec 005](../005-gist-tags/spec.md) the suggestion stands with the tags before the TL;DR.*
3. **Given** a finished gist, **When** I tap a time in the key points, in what watching adds or in the transcript, **Then** the video opens on
   YouTube at that moment, the gist stays open in Winnow, and the video is marked as watched.
4. **Given** a gist with what watching adds, **When** I read that part, **Then** each entry has its time and its text, filler is named as such in
   words, and entries that the suggestion marks are "worth jumping to"; **When** watching adds nothing, **Then** the gist says so; **When** the
   list was never made, **Then** the part is left out.
5. **Given** a finished gist, **When** I agree or say what it should have been, **Then** one tap records it, and I can then add ready-made
   reasons and the watched mark with one tap each, write my own words and save them with a button, or remove the rating, without leaving the
   gist. *After v0.3.1 there are no words and no watched mark to set by hand (FR-019).*
6. **Given** a rated or unrated gist, **When** I ask for a new suggestion, **Then** the old one stays readable with a note that a new one is
   being made, and the new one takes its place by itself.
7. **Given** a link that is not a YouTube video, **When** I submit it, **Then** I am told so at the field and my text is still in it; **Given** a
   video that I already have, **When** I submit it, **Then** I am taken to it.
8. **Given** an item that failed, **When** I look at it in the library or open it, **Then** I see why, and can retry it there when a retry can
   help.
9. **Given** a gist, **When** I choose to delete it, **Then** Winnow asks first, naming the gist; for a rated one it says what is kept and lets me
   forget the rating too; **When** I cancel, **Then** nothing has changed.
10. **Given** a finished gist, **When** I open it, **Then** its transcript is closed; **When** I open the transcript or follow a key point into
    it, **Then** I see all captions with their times, at the place of that key point.

---

### User Story 2 - Go from gist to gist on a large screen (Priority: P1)

On my computer the list of gists stays on the left. I choose one after another and read each beside the list, without going back to the library
and without opening tabs. On a tablet the list steps back to a narrow strip, and on a very wide screen the space is used for more columns, not
for longer lines.

**Why this priority**: It is what the new layouts are for, and the frame that the player, search and resume positions will be added to.

**Independent Test**: With a library of more than one page, open the same gist at 800, 1440 and 3440 px, choose other gists from the list, and
confirm the columns of FR-010, that the list keeps its place, and that no tab was opened.

**Acceptance Scenarios**:

1. **Given** a window 1280 px wide or more, **When** I choose another gist in the list, **Then** the gist and everything that belongs to it
   change, the list stays where I had scrolled it to, and the chosen gist is marked in it.
2. **Given** a window from 768 to 1279 px, **When** I open a gist, **Then** the list is a strip of pictures; **When** I open the strip, **Then** the
   full list lies over the page until I choose a gist or close it.
3. **Given** a window 2400 px wide or more, **When** I open a gist, **Then** the transcript has a column of its own, and the lines of the gist are
   no longer than on a laptop.
4. **Given** a large screen, **When** I rate, delete or retry a gist, or a new suggestion arrives, **Then** the list shows the same as the gist
   at once.
5. **Given** I am reading a gist on a large screen, **When** I submit a new link, **Then** it appears at the top of the list and the gist I am
   reading stays.
6. **Given** a large screen and an item that is waiting, in progress or failed, **When** I choose it, **Then** its status or its reason stands
   where the gist would be, and the gist takes its place when it is ready.
7. **Given** a large screen, **When** I open Winnow without having chosen a gist, or have just deleted the one that was open, **Then** the full list
   is there, and beside it a short text invites me to choose a gist or paste a link. No gist opens by itself.
8. **Given** a large screen, **When** I open an older gist from a rating, a bookmark or by submitting its link again, **Then** the list stays where
   it is, and the gist is marked in it when I scroll to it.
9. **Given** any layout, **When** I look for something that Winnow cannot do yet, such as playing or search, **Then** there is no button, empty
   frame or announcement for it. *Since [spec 006](../006-video-player/spec.md) Winnow plays videos, and since
   [spec 009](../009-library-search/spec.md) it can search the library.*

---

### User Story 3 - Nothing I am doing gets lost (Priority: P1)

While I write why I disagree, a new suggestion comes in or I turn the tablet. What I wrote is still there, and it is saved when I press Save, not
before. When I go back, I am where I was.

**Why this priority**: Losing words is the kind of fault that makes me stop writing them, and ratings are what Winnow learns from. A page that
changes without being loaded again has more ways to lose something than today's pages.

**Independent Test**: Type into the reason field, and before saving have a new suggestion arrive, tap a ready-made reason, and change the width of
the window across two layouts. Confirm that the words are still there and not saved, then save them and confirm that they are.

**Acceptance Scenarios**:

1. **Given** I am typing a reason, **When** a live update changes the gist, **Then** my words, the focus and the cursor stay as they are; **When** I
   then press Save, **Then** the words are saved, also when I typed nothing after the update.
2. **Given** I typed words that I have not saved, **When** I tap a verdict, a ready-made reason or the watched mark, **Then** that tap is saved at
   once, and my words stay in the field and are not saved with it.
3. **Given** I typed text that I have not saved, **When** I choose another gist, go back or open another page, **Then** Winnow asks whether to leave
   without saving; **When** I stay, **Then** everything is as it was; **When** I leave, **Then** the text is gone and was not saved anywhere;
   **When** nothing is unsaved, **Then** nothing is asked.
4. **Given** I am reading or typing, **When** the window changes from one layout to another, **Then** the same gist is open at the same place, and
   what I typed and what I had unfolded is still there.
5. **Given** a page that was in the background or without a connection, **When** I come back to it, **Then** it shows the current state without
   being reloaded.
6. **Given** I scrolled down the library and opened a gist, **When** I go back, **Then** I am at the same place in the library.
7. **Given** the address of a gist, **When** I open it in a new tab, reload it or keep it as a bookmark, **Then** I get that gist in every layout.
8. **Given** Winnow cannot be reached, **When** I save something, **Then** it says that this was not saved, keeps what I entered, and lets me try
   again.
9. **Given** my session has ended while I have words that are not saved, **When** Winnow notices, **Then** it says so and does not leave the page
   until I choose to sign in.

---

### User Story 4 - Get in, however my copy is protected (Priority: P1)

Whoever runs the copy has chosen no protection, a username and password, or sign-in through their own provider. Each works as before, and its
pages belong to the new design.

**Why this priority**: Without it, two of three kinds of copies cannot be opened, or worse, can be opened by anybody.

**Independent Test**: Start Winnow in each of the three modes, open the address of a gist, and confirm that I get there directly, after the
form, or after the provider, and that without signing in nothing of the library can be seen.

**Acceptance Scenarios**:

1. **Given** a copy without protection, **When** I open it, **Then** I am in, and nothing offers to sign in or out.
2. **Given** a copy with a username and password, **When** I open the address of a gist without a session, **Then** I am asked to sign in and then
   see that gist; **When** the username or the password is wrong, **Then** a message says that one of them is, without saying which; **When** I
   tried too often, **Then** the page says that I have to wait.
3. **Given** a copy that uses a provider, **When** I open the address of a gist without a session, **Then** I am sent to the provider and then see
   that gist.
4. **Given** a copy that uses a provider, **When** I sign in there with an account that is not allowed, or the sign-in fails, **Then** a page says
   which of the two happened and what I can do, and no session exists.
5. **Given** a session, **When** I sign out, **Then** I see that I am signed out, and going back in the browser shows none of my gists.
6. **Given** protection and no session, **When** any address is opened, **Then** nothing about the library reaches the browser.

---

### User Story 5 - See and correct my taste (Priority: P2)

The Taste page has everything it has today, in the new design: the description, my ratings, the export, the two resets and the check.

**Why this priority**: It is needed for the release, since all pages are replaced together, but it is opened less often than a gist.

**Independent Test**: On a phone and on a large screen, change the description, correct the rating of a deleted gist, export, run a check, stop
another one, and reset both parts, and confirm that each has the same effect as in version 0.2.1.

**Acceptance Scenarios**:

1. **Given** the Taste page, **When** I open it, **Then** I see the description, my ratings from the newest on, the way to the check, and the
   export.
2. **Given** the description, **When** I save a change, **Then** I see that it was saved; **When** it is empty or too long, **Then** it is not
   saved, a message says why, and my text is still in the field.
3. **Given** I wrote my own description, **When** the one that comes with Winnow has changed since, **Then** I am told and can read it; **When** I
   ask for the default, **Then** Winnow shows it and asks before it replaces mine.
4. **Given** more ratings than fit on the page, **When** I scroll on, **Then** older ones follow, those of deleted gists included; from each I
   can open the gist, or the video when the gist is deleted, and correct or remove the rating.
5. **Given** some ratings, **When** I choose to forget them all, **Then** Winnow says how many there are and asks first.
6. **Given** rated gists, **When** I open the check, **Then** I see what it would judge and with how many model calls; **When** I start it,
   **Then** I see its progress, can leave and come back, and can stop it; **When** it has ended, **Then** I see its result with everything that
   003 FR-032 and FR-033 ask for.
7. **Given** the Taste page, **When** I export, **Then** I get the same file as from the HTTP API.

---

### User Story 6 - Use it with the keyboard or a screen reader (Priority: P2)

I can do everything with the keyboard alone, and a screen reader tells me where I am and what changed.

**Why this priority**: It works today, because the pages are plain pages. An interface that changes in place loses it unless it is asked for.

**Independent Test**: With the keyboard only, submit a video, open its gist from the list, rate it with a reason, and delete it, and confirm at
each step that the names, headings, states and messages that a screen reader is given are right.

**Acceptance Scenarios**:

1. **Given** any page, **When** I move with Tab, **Then** I reach every control in the order of reading and always see where I am; a link at the
   start takes me past the list to the gist.
2. **Given** I choose a gist in the list or open another page, **When** it is there, **Then** the title of the browser tab names it, and a screen
   reader hears its heading.
3. **Given** a question such as "Delete this gist?" or the opened strip of FR-010, **When** it appears, **Then** the focus is in it and stays in it,
   Escape closes it without changing anything, and the focus returns to where it was.
4. **Given** a live update, **When** it changes something, **Then** the focus does not move, and a screen reader hears a change of status without
   being interrupted.
5. **Given** a verdict, my own verdict, a close call, filler, a marked part or the gist that is open in the list, **When** colours cannot be told
   apart or seen, **Then** words or other signs say the same.
6. **Given** a browser zoomed to 400%, **When** I use Winnow on a laptop 1280 px wide, which leaves 320 px, **Then** I get the
   phone layout, nothing is cut off, and no page scrolls sideways.
7. **Given** a system set to less motion, **When** something changes, **Then** nothing slides or spins.

---

### User Story 7 - Do the same through the HTTP API (Priority: P3)

A script of mine can do and see whatever the interface can, including following a video's progress as it happens.

**Why this priority**: The rule holds today and later channels rely on it. The interface no longer needs parts that only pages could use, so
those become part of the API.

**Independent Test**: With the API alone, go through the list of FR-002 and confirm that each entry can be done, and that everything a gist shows
is in the answer.

**Acceptance Scenarios**:

1. **Given** any entry of FR-002, **When** I use the API for it, **Then** it has the same effect and follows the same rules as in the interface.
2. **Given** a submitted video or a running check, **When** I follow it through the API, **Then** I receive each change when it happens, as data.
3. **Given** any page, **When** I ask the API for what it shows, **Then** all of it is there, including what today only the pages know (see
   Assumptions).
4. **Given** protection and no session, **When** I call any operation, **Then** it is refused and nothing is returned or changed.

---

### Edge Cases

- The library is empty: on every layout the first thing to do is to paste a link, with a sentence on what Winnow does with it. On a large screen
  this takes the place of the invitation in FR-013a.
- A video has no title yet or never got one: its link stands in its place. A long title or a long word breaks onto the next line.
- YouTube's picture for a deleted video has another shape: nothing moves when it arrives.
- The transcript of a video of several hours has thousands of lines: the gist can be read and used while it loads, and choosing another gist stays
  as fast as SC-003.
- The gist that is open was deleted in another tab or on another device: at the next thing I do with it, Winnow says that it is gone and leads
  to the library.
- The address of a gist that does not exist: a page says so and links to the library.
- A new video arrives at the top of the list while I read further down: what I am reading does not move.
- A phone drops a page from the background, or its browser closes a tab without asking: text that was not saved is gone.
- Two gists are chosen quickly one after the other: the last one chosen is shown, also when the first answers later.
- An answer that was on its way when a newer live update came does not undo the update.
- A phone on its side keeps the phone layout (FR-010) and is only about 390 px high: every function can be reached, and what stays fixed on the
  screen leaves at least two thirds of the height to the gist.
- The display of a small laptop is scaled up, for example 1366 × 768 at 150%: the shorter side of its screen is then under 600, so it counts as a
  phone and gets the phone layout.
- A window is exactly on a boundary, for example 1280 px: it gets the larger of the two layouts.
- Winnow is updated while it is open in a browser: loading the page again shows the new version, without clearing anything by hand.
  Winnow may load it by itself when the owner goes to another gist or page and nothing is unsaved. The list then starts at its top, once.
- JavaScript is switched off: a sentence says that Winnow needs it.
- Two tabs or devices are open: FR-026 says what each shows. Of two edits to the same rating or description, the last one saved counts, as today.

## Requirements *(mandatory)*

### Functional Requirements

**The move**

- **FR-001**: All pages of the web interface MUST be replaced in one release. That release MUST NOT contain any of the old pages, or a way to
  switch between old and new.
- **FR-002**: Everything that the interface of version 0.2.1 shows or does MUST also be shown or possible in the new one, in every layout. The
  requirements of specs [001](../001-youtube-gist/spec.md) and [003](../003-owner-taste/spec.md) on what the interface shows and does still
  apply, except where the Assumptions say otherwise. The list to check against:

  | Area | What it does |
  |---|---|
  | Submitting | A YouTube link in any form; a message for anything else; a known video opens instead of being added again |
  | Library | All items, newest first, older ones following while scrolling; picture, title, channel, length; status, or reason of failure; my verdict or else the suggestion; close call; retry; delete |
  | Progress | Each status by its name, on the library and on the item, without reloading |
  | Failure | The reason in plain words, on the library and on the item; retry where it can help |
  | Gist | Title, picture, channel with its link, length, link to the video; TL;DR; who it is for; key points with time, text, quote, mark and way into the transcript; notes on missing parts, on automatic captions and on another language; model, provider and language of the gist |
  | What watching adds | Each entry with time, text, filler or substance, and mark; the sentence for an empty list; nothing for a list never made |
  | Suggestion | Verdict, reason, close call; being made again; failed, with another try; what it was based on; making it again |
  | Rating | Agree or correct in one tap; the four ready-made reasons; my own words, now saved with a button; my verdict above the suggestion; change; remove |
  | Watched | Set when the video is opened from Winnow, by whichever link and button; set and removed by hand |
  | Transcript | All captions with their times; their language and kind |
  | Deleting | A question first; what is kept of a rated gist; forgetting the rating too |
  | Taste | The description with its limit, its default, and the note on a changed default; ratings from the newest on, those of deleted gists included; correcting and removing one; export; both resets, each after a question |
  | Check | What it would do; start; progress; stop; stopped or interrupted; the result with its table, too few ratings, wrong Skips, failures, differences, date and details |
  | Getting in | All three modes; sign out; access denied; sign-in failed; signed out |

- **FR-003**: Winnow MUST NOT show anything for a feature that it does not have: no disabled button, no empty frame, no announcement.
- **FR-004**: No control of the design research that Winnow does not have today belongs to this feature. That leaves out previous and next gist,
  copy link, keyboard shortcuts with their overview, and the settings screen with theme, text size and hiding the transcript, next to
  everything that the Assumptions list for later specs.
- **FR-005**: An update from version 0.2.1 MUST keep all gists, ratings, transcripts, the description and the last check. The addresses of the
  library, a gist, the Taste page, a rating, the check and the sign-in page MUST stay the same.
- **FR-006**: Winnow MUST still run as one container, without an additional service. The documentation MUST match the new interface and MUST say
  that JavaScript is needed.
- **FR-007**: The interface MUST NOT load anything from other servers, except the pictures of videos from YouTube, as today.
  *Since [spec 006](../006-video-player/spec.md) also YouTube's player, once the owner starts a video (006 FR-031).*

**Layouts**

- **FR-008**: Every function MUST work on a screen 360 px wide without scrolling sideways. Every control MUST be at least 44 × 44 px in every
  layout, except links within running text.
- **FR-009**: Colours MUST be those of the Highlighter scheme of the design research, in light and dark following the system. Watch, Skim and Skip
  have their own colours and always their word. The gist that is open MUST be marked in the list, by the scheme's marker colour and not by colour
  alone.
- **FR-010**: The interface MUST have these four layouts, chosen by the width of the window. Widths are CSS pixels. A phone MUST keep the phone
  layout when it is turned: a device counts as a phone when the shorter side of its screen is under 600.

  | Layout | Width | Library and list | Gist | Transcript |
  |---|---|---|---|---|
  | Phone | under 768 | A page of its own | A page of its own, with a way back | At the end of the gist, closed at first |
  | Tablet | 768 to 1279 | A strip of pictures at the side, which opens over the page as the full list | Left column | Right column, below the video's place (FR-013) |
  | Laptop and desktop | 1280 to 2399 | Left column | Middle column | Right column, below the video's place |
  | 21:9 full screen | 2400 and up | Left column | Second column, at most about 760 px wide | A column of its own, beside the video's place |

- **FR-011**: The list beside a gist is the library: the same items in the same order, with what FR-002 names for the library, and older ones
  following while scrolling. The strip of the tablet layout shows the same items as pictures, each with its title for screen readers.
  *Changed by [spec 009](../009-library-search/spec.md): during a search, list and strip have only what it finds.*
- **FR-012**: Where columns stand side by side, each MUST scroll on its own. Choosing a gist MUST change only what belongs to the gist, starting
  at its top, and MUST NOT move the list or open a tab. The same holds for a gist that was opened from anywhere else: when it is not in the loaded
  part of the list, the list MUST NOT jump or load up to it, and the gist is marked once the owner scrolls to it.
- **FR-013**: The layouts from 768 px on have a place for the video, where a later spec adds the player without moving anything else. Until then
  the video's picture stands there with "Watch on YouTube", no larger than it stays sharp. On a phone both stand with the title. An item without
  a gist has them too, and no transcript. *Since [spec 006](../006-video-player/spec.md) the player stands there. The picture before it has the same
  size and may be a little soft on a very wide screen, so that nothing moves when the player comes.*
- **FR-013a**: When no gist is chosen, the layouts from 768 px on MUST show the full list, also on a tablet, and beside it a short text that
  invites to choose a gist or paste a link. Winnow MUST NOT open a gist by itself.
- **FR-014**: When the width changes from one layout to another, the open gist, the reading position, typed words, unfolded parts and an open
  question MUST stay.
- **FR-015**: The field for a new link MUST be at the top of the library on a phone and in the bar at the top in the other layouts, on the
  library and on every gist, but not on the pages of FR-016. The bar has the way to the library, the Taste page and, with a session, signing out.
  *After v0.3.1 the Taste page is called Settings, at `/settings`, and the address `/taste` is gone ([contracts/ui.md](contracts/ui.md)).*
- **FR-016**: The Taste page, the check, a single rating, and the sign-in pages have one column at reading width in every layout, without the list
  of gists.

**The gist**

- **FR-017**: The parts of a gist MUST have the order of User Story 1, scenario 2, in every layout. From 768 px on, the transcript stands in its
  column and not at the end. *Since [spec 005](../005-gist-tags/spec.md) the suggestion comes before the TL;DR. After v0.5.0 what the suggestion was
  based on is in the closed panel "About this gist", with the dates, the models and what watching adds; on a phone it follows the transcript.*
- **FR-018**: **What watching adds** MUST follow the key points directly, in the gist column in every layout, under a heading of its own. An entry
  looks like a key point, with its time in the same place, so that both read as places in the video. Substance has the same weight as a key
  point; filler steps back in muted text and carries the word "filler". "Worth jumping to" looks the same in both lists.
  *After v0.5.0 the list is in the panel "About this gist". Entries that the suggestion marks also stand among the key points, in the order of the
  video ([contracts/ui.md](contracts/ui.md)).*
- **FR-019**: The rating MUST stand in the same block as the suggestion, after its reason and who the video is for, with the choices and wording of
  spec 003. The buttons and reasons that the mockups draw in the rating slot are older than that spec and do not apply.
  *After v0.3.1 the block shows one verdict, the owner's or else Winnow's. The reason and the rating open on request, and the rating has only the
  verdicts and the ready-made reasons, saved with each tap, here and on the page of the rating. The owner's own words can no longer be typed, nor
  the watched mark set or removed by hand ([contracts/ui.md](contracts/ui.md)); the HTTP API still does both. What User Story 3 asks for typed
  words holds for the description. Since [spec 005](../005-gist-tags/spec.md) who the video is for is in the part that opens, too.*
- **FR-020**: Every time in a gist MUST be an ordinary link to that moment on YouTube, so that a phone can open it in its YouTube app and a browser
  in a new tab. Opening it with a tap, a click, the middle button or the keyboard sets the watched mark at once, and a rating that shows the mark
  changes without reloading. Browsers do not tell a page when a link is opened from their own menu; the mark can then be set by hand, as today.
  *Since [spec 006](../006-video-player/spec.md) a tap, a click or Enter plays from there in Winnow, and the mark comes with playing. The middle button,
  Ctrl, Cmd and the browser's menu still open YouTube.*
- **FR-021**: A transcript that stands in its own column MUST be open. Following a key point into the transcript MUST show and mark that place
  without moving the gist out of view.

**Staying up to date, and saving**

- **FR-022**: Statuses, finished gists, new suggestions and the progress of a check MUST appear without reloading and without the browser asking
  again and again.
- **FR-023**: After a lost connection, or on return from the background, Winnow MUST reconnect by itself and show the current state, also of
  what finished in between.
- **FR-024**: A live update MUST NOT change what the owner is typing, move the focus or the cursor, close what is unfolded, or move what is being
  read.
- **FR-025**: A verdict, a ready-made reason and the watched mark on a gist MUST be saved at once with the tap that chooses them. Words that the
  owner types MUST be saved only with a Save button. Winnow MUST NOT save, or keep for later, text that was not submitted: not when the field is
  left, not with a tap on something else, and not when the page is closed. Words that were saved earlier stay as they are until then.
  *What is typed into the search of [spec 009](../009-library-search/spec.md) is no such text: its tab keeps it, also after loading again.*
- **FR-025a**: After pressing Save, the owner MUST see that the words were saved. While words are typed and not saved, that MUST be visible too.
- **FR-025b**: Before anything the owner does in Winnow replaces or closes text that is not saved, Winnow MUST ask whether to leave without saving,
  with the choice to stay. This holds for the reason on a gist, the description, and the correction of a rating, and for every way to leave:
  another gist, back and forward, another page, a link to a known video, and signing out. Reloading or closing the tab MUST bring up the
  browser's own question, where the browser has one. Winnow MUST NOT ask when nothing is unsaved, and not a second time when the owner has just
  confirmed deleting the gist or the rating, or resetting the description.
- **FR-026**: Within a window, what the list and the gist show of the same item MUST agree at all times, also after a rating, a retry or a
  deletion. New items, statuses and suggestions MUST also reach other open tabs and devices, as today; a rating or a deletion made there shows
  at the latest when the gist is opened again.
- **FR-027**: While something loads, the interface MUST show that it does. When loading or saving fails, it MUST say so in plain words, keep what
  the owner entered, and offer to try again. It MUST NOT show something as saved that is not.
- **FR-028**: Back and forward in the browser MUST lead through the library, gists and pages as they were visited, and back to the same place in
  the library.

**Getting in**

- **FR-029**: All three modes of spec 001 (FR-026 to FR-032) MUST work as today, with sign-in pages in the new design. After signing in, the owner
  MUST land on the address that they had opened.
- **FR-030**: Without a session, where one is needed, nothing but the sign-in pages and files that hold no data of the owner MUST be reachable.
- **FR-031**: When a session has ended while a page is open, Winnow MUST say so or lead to the sign-in, and MUST NOT leave the page by itself while
  there are words that are not saved.

**Keyboard and screen readers**

- **FR-032**: Every function MUST be usable with the keyboard alone and with a screen reader, as User Story 6 describes. The interface MUST meet
  WCAG 2.2, level AA, in light and dark.

**HTTP API**

- **FR-033**: Everything that the interface shows or does MUST be possible through the documented HTTP API, with the same rules and the same
  authentication, except signing in itself. This includes following the progress of items and of a check as it happens.
- **FR-034**: The interface MUST use the same HTTP API that is documented for others, so that neither can do something that the other cannot.

**The public project**

- **FR-035**: Tests, examples, screenshots and documents of this feature MUST use invented gists or freely licensed videos that were not chosen
  from a real person's copy (constitution, Principle VI), and placeholders for every address.

### Key Entities

This feature stores nothing new and changes nothing that is stored. It shows the entities of specs 001 and 003: item, gist, transcript,
suggestion, rating, what watching adds, taste description and check.

- **Layout**: One of four arrangements of the same parts, chosen by the width of the window, and by whether the device is a phone
  (FR-010). It is not a setting and is not stored.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of the entries of FR-002 can be completed in each of the four layouts.
- **SC-002**: At 360, 767, 768, 1279, 1280, 2399, 2400 and 3440 px, and on phones held sideways, in light and dark, no page
  scrolls sideways and no control is smaller than 44 × 44 px, except links within running text.
- **SC-003**: On a large screen, going from one gist to another takes one click, and the other gist can be read within 1 second in a library of 500
  gists. After ten gists in a row, no tab was opened and the list has not moved.
- **SC-004**: Typed words are still in the field, with the focus and the cursor, in 100% of the cases of User Story 3: a live update while typing,
  one just after the last letter, a tap on a verdict or a ready-made reason, changing the layout, and a save that fails. They are saved in 100%
  of the cases after pressing Save, and in none before.
- **SC-005**: Agreeing takes one tap and correcting at most two; a video that is already there is open within 2 seconds of submitting its link; as
  in 003 SC-001 and 001 SC-006.
  *After v0.3.1 agreeing takes two taps as well: one opens the choice, one makes it.*
- **SC-006**: A change of status is on the screen within 2 seconds, and within 5 seconds of returning to a page that was in the background.
- **SC-007**: Opened on a phone for the first time, over a connection of 10 Mbit/s, the library can be read and used within 2 seconds.
- **SC-008**: An automated accessibility check finds no violation of WCAG 2.2 A or AA on any page, in any state of FR-002, in light or dark, and
  the test of User Story 6 passes as an automated test.
- **SC-009**: After an update of a copy with data from version 0.2.1, 100% of its gists, ratings and transcripts, its description and its last check
  are there, and every address of FR-005 opens the same thing as before.
- **SC-010**: 100% of the entries of FR-002, except signing in, can be completed with the HTTP API alone.
- **SC-011**: In each mode of protection, 100% of the addresses that show or change data are refused without a session, as in 001 SC-009.
- **SC-012**: The automated browser tests of all user stories pass in the engines of Chrome, Safari and Firefox before the release.

## Assumptions

**Scope**

- Later specs, each of its own: playing videos inside Winnow, following the current key point, readable transcript paragraphs, archiving, key point
  pictures, exporting gists, search, resume positions, papers and articles. The export on the Taste page exists today and stays.
  *Search came with [spec 009](../009-library-search/spec.md).*
- With them go the parts of the design research that only serve them: the phone's watch view, "Play video" and "Play the marked points", the
  marker strip, "Back to now", the type filter, selecting several gists, and their settings.
- For the spec that adds previous and next gist: let the list jump to the place of a gist that was opened from elsewhere, with the newer and older
  ones around it. That needs the library to load in both directions. Noted in the [backlog](../../docs/backlog.md#best-parts-only).
- The technology and its packages are chosen in the plan.
- Going back to version 0.2.1 and supporting clients of the old API are not needed. The release notes say what changes for clients.

**Where this differs from the design research**

| The design research has | This feature |
|---|---|
| Previous and next gist, copy link, keyboard shortcuts, settings | Left out (FR-004) |
| A player, before anything plays, with two play buttons | The picture and "Watch on YouTube" (FR-013) |
| No screen for a library without a chosen gist | The list and an invitation (FR-013a) |
| For a video that is already there, an offer to open it | Opens it, as today |
| The number of key points, and the date a gist was added | Left out: not shown today |
| No retry and delete in the rows of the list | Kept in the rows, because they are there today |
| No way from a key point into the transcript | Kept, because it is there today (001 FR-016b) |
| Text and marks of the rating slot | Replaced by spec 003 (FR-019) |
| No place for what watching adds | Gets one (FR-018) |
| No colour for failures and for deleting | The plan adds one to the scheme, with the contrast of FR-032 |
| A link that skips the list; signs for loading and for a lost connection | Included, see the next list |

**What is new all the same**, because pages that change in place would otherwise be worse than today's:

- A link that takes the keyboard past the list to the gist, and signs for loading.
- A message when something could not be saved or loaded, with another try. Today a failed save goes unnoticed.
- A question before leaving text that is not saved (FR-025b).
- A message when the session has ended while words are not saved (FR-031), and one after too many sign-in attempts, which today give a bare
  error page.
- Submitting a link while reading a gist on a large screen, because the field is in the bar at the top (FR-015).

**What this changes in earlier specs**

- 003 (contract of the web interface): forms no longer have to work without JavaScript, and the words of a reason are saved with a button instead of
  when the field is left. The page that corrects one rating keeps its one Save button for everything on it.
- 001 FR-016b: the transcript is closed by default only on a phone. In the other layouts it has its own column, where it does not obscure the gist.
- A verdict is called Watch, Skim or Skip everywhere, as in the design research, and no longer "Worth watching", "Worth skimming" or "Safe to
  skip". It is still presented as a suggestion (001 FR-012b).
- With a username and password, signing out leads to a page that says so (User Story 4, scenario 5), and no longer to the sign-in page.
- The contracts for pages of 001 and 003 describe pages that no longer exist after this feature. The plan replaces them with one.

**What only today's pages know** (found 2026-12-24; FR-033 needs it in the API)

- Changes as they happen: the live stream sends finished pieces of a page and no data.
- For a rating that was considered for a suggestion: which gist it belongs to, and whether that gist was deleted.
- How many ratings there are in all, which the question before forgetting them names.
- On the page of one rating: the TL;DR of its gist, which nothing else shows once the gist was deleted.
- How the copy is protected, which decides whether there is something to sign out of.

**Other**

- Browsers: the current and the previous major version of Safari (iPhone, iPad and Mac), Chrome, Edge and Firefox. The tests use the engines of
  these browsers, not real phones and tablets (SC-012).
- Nobody has to go through Winnow with a real screen reader or on a real device before the release. What only that would show is not known until
  the owner uses it; faults found then are fixed afterwards.
- API tokens stay deferred, as in 001 (Assumptions). On a protected copy a script uses the session of a browser, and never the owner's password
  (constitution, Principle VI).
- The library has one owner (constitution, Principle II). Several open tabs and devices are theirs.

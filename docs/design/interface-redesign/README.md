# Interface redesign: design research

> **Status: research input, not a spec.** This records the interaction design worked out on 2026-12-21 for the gist page, the player and
> the library. Work on it starts with `/speckit-specify`, as the constitution requires (Principle I); a spec may change anything here.
> It does not choose a UI technology.
>
> **Built so far** (2026-12-24, [spec 004](../../../specs/004-interface-rearchitecture/spec.md)): the layouts and the colours, with the functions Winnow
> had. See [What spec 004 built differently](#what-spec-004-built-differently).

The mockups are lo-fi renders: they show the interaction, not finished visuals. The hi-fi design needs everything in
[Controls, states and accessibility](#controls-states-and-accessibility) as well.

| File | What it is |
|---|---|
| [`mockups.html`](./mockups.html) | All mockups and notes as one self-contained page. Open it in a browser; it follows the system's light or dark setting and uses the system's fonts. Its colour buttons try the other schemes on every mockup. |
| [`tokens.css`](./tokens.css) | The chosen colour scheme (Highlighter) as CSS custom properties, light and dark. |
| [`tokens.json`](./tokens.json) | The same tokens as data, with what each one is for. |

Every video, paper, article, channel and gist in the mockups is invented (Principle VI).

## What the redesign fixes

1. A key point's timestamp opens YouTube in a new tab. Reviewing three gists means three tabs, and the owner loses their place in Winnow.
   Videos should play inside Winnow, from the key point tapped.
2. When a video plays on from one key point into the next, the next one should be highlighted, so the owner always sees where they are.
3. The transcript is a list of caption lines, not readable paragraphs, which makes a talk very hard to read.

## Fixed rules

- **Mobile first**: everything works one-handed on a 360 px wide phone, with no sideways scrolling and touch targets of at least 44 px.
  Then it adapts to larger screens.
- **Light and dark** follow the system setting. A theme setting may override it.
- **Gist page order**: title and source line, TL;DR, verdict (with reason and who it is for), key points, then the transcript.
- **The verdict is advice only.** Items are never hidden, filtered or sorted by it. The library stays newest first.
- **The gist is fully readable without playing anything.** Reading it is often all the owner needs.
- **A slot for the rating** sits right after the verdict's reason: agree with the verdict in one tap, or pick the one it should have been,
  with optional one-tap reasons such as "padded" or "the gist was enough". Its design belongs to the taste spec
  ([learning the owner's taste](../../backlog.md#learning-the-owners-taste)); this design only keeps room for it.

## Decisions (2026-12-21)

| Topic | Decision |
|---|---|
| Desktop | A docked player: the gist and its key points are the focus, with everything side by side and **no tabs**. |
| List of gists | Sits on the left on large screens, so the owner moves between gists without going back to the library. |
| Phone | The reading page has no player until something plays. Playing opens a full-screen **watch view** with tabs: Key points (opens first), Gist, Transcript. |
| Phone while playing | The player stays on screen for as long as the video plays: leaving the watch view docks it at the top of the reading page until it is paused or closed. |
| Two ways to play | "Play video" plays the whole video and the owner can jump to any key point. "Play the N marked points" plays only the key points marked worth jumping to. |
| Transcript | Secondary: kept so a gist can be checked. Shown smaller and muted, and can be switched off in settings. |
| Videos that can't be embedded | Winnow downloads an archived copy and plays that. YouTube opens only when there is no copy yet. |
| Layouts | Four: phone, tablet, laptop and desktop, full 21:9. 21:9 at a third shares the tablet layout; at half, the laptop and desktop layout. |
| Key point pictures | Kept on laptop, desktop and 21:9 layouts, Auto by default. Whether they help is to be judged in use. |
| Export | A gist exports as Markdown or JSON, with key points and the transcript or article text. Details to be decided. |
| Colour | The Highlighter scheme, chosen for accessibility (see [Colour](#colour)). |

## Layouts by width

Widths are CSS pixels, which is what layouts respond to. A modern phone's screen has two to three times as many physical pixels but reports
about 360 to 440: an iPhone 16 Pro Max is 1320 physical pixels wide and reports 440.

| Layout | Width | Examples | Columns | Where the key points are |
|---|---|---|---|---|
| Phone | under 768 | iPhone 16 (393), iPhone 16 Pro Max (440), iPad mini (744) | One. Watch view full screen. | Reading page: after the verdict. Watch view: the Key points tab under the video. |
| Tablet | 768 to 1279 | 13-inch iPad Pro upright (1032 × 1376), 11-inch iPad Pro (834 × 1210), 21:9 at a third (1147 × 1440) | Two: gist, then player with the transcript under it. The list of gists is a rail of thumbnails that opens over the page. | Gist column, under the TL;DR and verdict, always beside the video. |
| Laptop and desktop | 1280 to 2399 | 1440 and 1920 monitors, 13-inch iPad Pro sideways (1376 × 1032), 21:9 at half (1720 × 1440) | Three: list of gists, gist, player with the transcript under it. | Middle column. |
| 21:9 full screen | 2400 and up | 3440 × 1440, 2560 × 1080 | Four: list, gist (capped at about 760 px), player, transcript beside the player. With the transcript off, the player takes its space. | Gist column. |

The rule that holds everywhere: **key points stay in the gist column, after the verdict**. Only the phone's watch view moves them, into its
Key points tab. The player column carries only the marker strip under the video.

On tall, narrow windows (tablet layout), the extra height goes to the transcript under the player. A phone turned sideways shows the video
full screen with the current key point and previous and next buttons beside it, not on top of it (see the YouTube rules below).

## Playing and following along

- **Where play starts**: every key point's time is a play button. "Play video" starts at the beginning; "Play the N marked points" starts the
  first marked point. On large screens, before anything plays, the player column shows the thumbnail with both buttons. Nothing autoplays.
- **Winnow's row under the video**: previous and next key point, back and forward 10 seconds, play or pause, time, speed (0.75 to 2×), and a
  switch between the whole video and marked points only. The player's own controls (volume, captions, quality, full screen) stay inside the
  video.
- **Marker strip**: under the video, never over it. One tick per key point, marked points in the mark colour, the current one larger and
  in the "now" colour. Tapping a tick jumps to that key point.
- **The current key point** is the last one whose time has passed. It gets the "now" background, a ring and the words "Now playing"; the list
  keeps it in view. The YouTube player sends no progress events, so Winnow reads the player's position a few times a second.
- **Scrolling away** stops the list following and shows a "Back to now" button with the current point's time; tapping it returns.
- **Marked points only**: each marked part plays until the next key point's time, then the next marked part starts. The YouTube player
  can start and stop at given times. The phone's watch view lists only the marked points and shows "Marked points · 2 of 3"; one tap
  switches to the whole video from the current moment.

### YouTube's rules that shape the layouts

From two pages on Google for Developers, read 2026-12-21: "YouTube API Services: Required Minimum Functionality" and "YouTube Player
API Reference for iframe Embeds". (Not linked: the repository's hygiene test allows links only to a fixed list of hosts.)

- An embedded player must be at least 200 × 200 px. At full phone width (360 × 203) it cannot shrink into a small floating mini-player.
  This is why the phone has a watch view and why a collapsed player pauses.
- Nothing may cover any part of the player, so markers, labels and controls sit outside it.
- Playback may start on its own only when more than half the player is on screen, and only one player per screen may do so.
- Errors 101 and 150 mean the owner blocks embedding; 153 means the request lacked a referrer or client identification.

## When a video can't play from YouTube

Winnow tries three sources in order, and the gist shows which one is playing:

1. **The YouTube embed**, when the owner allows embedding. Winnow stores whether they do when it writes the gist, so the library and the gist
   can say so before anything is tapped. If playback still fails (errors 101 or 150), the next source takes over.
2. **The archived copy**, played by Winnow's own player. It keeps working if the video is later made private or removed; the library then
   says "Removed from YouTube, archived copy plays". Winnow's own player has none of YouTube's limits: exact position events,
   picture-in-picture and a small floating player are all possible.
3. **Open on YouTube** at the key point tapped, only while there is no archived copy. The panel shows download progress and "Archive now".

Risks to weigh in the spec: YouTube's terms do not allow downloading outside its own features; storage is very roughly 1 GB an hour at 720p
and about twice that at 1080p; downloads fail or take time, so progress and retry are needed. A setting "Prefer the archived copy when
there is one" would give the archived player's advantages even when embedding works.

## Several gists in a row

- Laptop, desktop and 21:9: choosing another gist in the list changes the gist and player columns; the list keeps its scroll position.
- Every gist remembers its scroll position and where playback stopped; the library shows "Resume at 7:52" and a resume bar on the thumbnail.
- Previous and next gist buttons above the title (and on the phone's reading page), with keyboard shortcuts.
- At the end of a video: the rating slot and "Next gist".
- No tabs are opened. Videos that open on YouTube are the exception until an archived copy exists.

## Transcript

- Written as paragraphs when the gist is made: sentences and punctuation restored, a new paragraph at a long pause or change of topic,
  paragraph breaks lined up with key point times. Each paragraph starts with one timestamp that plays from there. More than one voice gets
  speaker names.
- Secondary: on large screens it sits under (or, at 21:9, beside) the player in smaller, muted text and follows along, highlighting the
  paragraph being spoken. On the gist page it is a collapsed row at the end, labelled as being for checking.
- A setting hides it everywhere; it stays stored for checking.
- Faithfulness (Principle IV) applies: paragraphs restore punctuation and breaks but never change the words.

## Key point pictures

- Laptop, desktop and 21:9 only. Phone and tablet keep the plain time buttons.
- Each key point shows a frame from its moment; the picture is the play button, with the time in its corner. The current point's picture
  gets the "now" ring. At 2400 px and up the pictures grow, because the gist column has a fixed width.
- Frames are taken when the gist is written, a second or two after the timestamp to avoid fades. That needs the video itself (the archived
  copy, or a short download of those moments): YouTube's own thumbnails exist only at a few fixed points.
- Papers: the figure or table a key point refers to, cut from the PDF. Text-only passages have no picture and the rows still line up.
- Setting: Auto (default), On, Off. Auto shows pictures only when a gist's frames clearly differ from each other (slides, demos,
  tutorials); a talking head gives near-identical frames that add nothing but height.
- Pictures are decoration for screen readers; the key point's text carries the meaning.

## Papers and articles

The page and the layouts stay the same. What changes is what sits in the player's place, and what a key point points to: a passage, not a
moment. The [backlog](../../backlog.md#more-kinds-of-content) has the order (web pages, then papers).

| Part | Video | Paper or article |
|---|---|---|
| What is added | A YouTube link | A PDF or paper page link (DOI), or a web article link |
| Source line | Channel · length | Authors · journal or publication · year · pages or reading time |
| Verdict labels | Watch, Skim, Skip | Read, Skim, Skip |
| What a key point points to | A time | Page and section, figure or table (papers); heading or paragraph (articles) |
| Player's place | Video player | PDF viewer with a switch to the extracted text (papers); a clean reader view (articles) |
| Tapping a key point | Plays from that time | Scrolls the source to the passage and highlights it, including the quote |
| The current key point | Follows playback ("Now playing") | Follows what is in view while scrolling the source ("You're here") |
| Marked points | Play the N marked points, moving on by itself | Read the N marked passages, moving on only with Next |
| Transcript row | Transcript, for checking | Extracted text, for checking (an article's reader view already is the text) |
| Can't load | Archived copy, then YouTube | Archived PDF or page snapshot (paywalls, removed pages), then the original |
| Phone full-screen view | Watch view | Source view: the passage fills the screen, the key point card sits at the bottom |
| Keyboard | <kbd>K</kbd> or <kbd>Space</kbd> plays and pauses | <kbd>Space</kbd> scrolls as normal; <kbd>,</kbd> and <kbd>.</kbd> still move between key points |

For the taste spec: if the stored verdict stays type-neutral (for example full, skim, skip) and only its label changes by source, a rating
works the same for every kind of content.

## Export

Principle VI requires an open, human-readable export; this is the first design for it.

- A gist exports as **Markdown** or **JSON**. Always included: source details, TL;DR, verdict with reason and audience, key points (time
  or location, text, quote, marked or not). On by default: the transcript, or a paper's or article's text.
- Large screens: an Export button in the toolbar above the gist, or <kbd>E</kbd>, opening a small dialog. Phone: Export in the gist's menu,
  as a sheet with Download, Copy and Share (the phone's own share sheet).
- Library: select several gists and export them together, as one Markdown file each or one JSON file holding all of them.
- Markdown timestamps link to that moment in the video (setting).
- `mockups.html` has a sample of each format.
- Open: a metadata block (front matter) at the top of Markdown for note apps; the rating once it exists; whether an archived video or saved
  PDF goes with the export or only a link to it.

## Colour

The **Highlighter** scheme: black and white neutrals, a yellow marker for the current key point (like highlighting a printout), and blue,
orange and grey verdicts. Values are in [`tokens.css`](./tokens.css) and [`tokens.json`](./tokens.json).

Why it was chosen over the others in the mockups (Ember, Harbour, Graphite):

- In a simulation of the common kinds of colour blindness (Machado, Oliveira and Fernandes, 2009, full severity), Watch, Skim and Skip stay
  clearly apart (CIE76 difference of 39 or more for red-green types; about 10 is where a difference starts to be noticed). In Ember with a
  berry Skim, Skim and Skip fell to between 3 and 17 for red-green types, and to 3 to 6 for the most common one.
- The current key point's yellow background is about three times as visible as Ember's pale peach.
- Its closest pair is the yellow "now" and orange Skim for red-green types (difference 28 to 54). They still differ, and one is a
  highlighted row while the other is a labelled chip.

Contrast (WCAG ratios):

| Pair | Light | Dark |
|---|---|---|
| Text on background | 18.1 | 16.9 |
| Muted text on surface | 6.9 | 7.1 |
| Watch, Skim, Skip labels on surface | 6.1, 5.8, 6.4 | 8.3, 8.5, 7.7 |
| Text on the "now" fill | 11.0 | 12.7 |
| "Now playing" label on the "now" background | 5.8 | 8.9 |
| Ring of the current key point on surface | 4.0 | 12.1 |

Verdicts and the current point always carry words, so no one depends on colour alone.

## Controls, states and accessibility

The hi-fi design needs all of these; the lo-fi mockups leave most of them out to keep the interaction visible.

- **App shell**: wordmark to the library; an add field for YouTube, paper and article links (Enter submits; it validates the link and, for a
  duplicate, offers to open the existing gist); search across titles, sources and key points; settings; a keyboard shortcuts panel; a
  "Skip to gist" link.
- **Library and list of gists**: search, a type filter (all, videos, papers, articles), newest first, rows with thumbnail, title, source,
  length, verdict, resume bar and archive state; a gist being written, with its steps; a failed one, with retry; the empty library on first
  run; arrow keys move through the list on desktop; select several to export.
- **Gist page**: back (phone), previous and next gist, open the original, copy link, archive state and "Archive now", export, the two play
  buttons, the transcript row, and a menu for the existing gist actions.
- **Player**: YouTube's own controls inside the video; Winnow's row under it; the marker strip; for archived copies, Winnow's own full
  controls and picture-in-picture; the end of a video (rating slot, next gist).
- **States**: loading skeletons, offline, video private or removed, source failed to load, download in progress or failed.
- **Accessibility**: visible focus on every control; touch targets of 44 px or more; "Now playing" in words, not only colour; screen readers
  hear the new key point quietly, and only while following; with reduced motion, the list jumps to the current point instead of scrolling.

### Keyboard (desktop)

| Keys | Action |
|---|---|
| <kbd>K</kbd> or <kbd>Space</kbd> | Play or pause (as on YouTube) |
| <kbd>J</kbd> / <kbd>L</kbd> | Back or forward 10 seconds (as on YouTube) |
| <kbd>,</kbd> / <kbd>.</kbd> | Previous or next key point |
| <kbd>Ctrl</kbd>+<kbd>,</kbd> / <kbd>Ctrl</kbd>+<kbd>.</kbd> | Previous or next gist |
| <kbd>M</kbd> | Marked points only, on or off |
| <kbd>T</kbd> | Show or hide the transcript |
| <kbd>E</kbd> | Export |
| <kbd>/</kbd> | Search |
| <kbd>?</kbd> | Keyboard shortcuts |
| <kbd>Esc</kbd> | Close the watch view, a dialog or a panel |

A click inside a YouTube embed sends key presses to YouTube, not to Winnow; Winnow should take focus back after a click on its own controls.

## Settings

One screen, grouped. On large screens the groups are a list on the left; on a phone, one scrolling page. Winnow's existing settings join
the same list.

| Group | Settings |
|---|---|
| Appearance | Theme (system, light, dark); text size; key point pictures (Auto, On, Off) |
| Playing videos | Play inside Winnow (off opens YouTube); prefer the archived copy when there is one; default speed; follow along; at the end of a video (show rating and next gist) |
| Archiving videos | Archive videos (off, only when embedding is blocked, every video); quality to keep; storage used; check for removed videos |
| Papers and articles | Open sources in (Winnow reader, original site); keep a copy of each source |
| Transcript and text | Show the transcript section |
| Export | Default format (Markdown, JSON); include transcript or article text; timestamps link to the video |
| Keyboard shortcuts | View all |
| About | Version |

## What spec 004 built differently

| Topic | Here | In spec 004 |
|---|---|---|
| Player's place | Player, or the thumbnail with two play buttons | The picture with "Watch on YouTube", until there is a player |
| Phone on its side | Video full screen | The phone layout: a screen whose shorter side is under 600 px is a phone, however it is held |
| Rating | Slot, with reasons such as "padded" | The rating of spec 003 with its four reasons |
| What watching adds | Not in the mockups | In the gist column, after the key points |
| Colours | No colour for failures; lines at 1.3:1 | Two more tokens: `danger` for failures and deleting, `field-line` for the edges of fields and buttons (3:1) |

Everything that needs a new function is left out, with nothing unfinished in its place.

## What spec 007 built differently

| Topic | Here | In [spec 007](../../../specs/007-marked-points/spec.md) |
|---|---|---|
| Where a marked part ends | At the next key point | Also where filler begins, so that it is not played as part of the point |
| Under the video | Previous and next key point, 10 seconds back and forward, play or pause, time, speed | "Previous" and "Next" for marked points only, while they play. The rest is in the player's own controls |
| Marker strip | A tick for every key point, a press jumps to it | A marked part is as long as it is, so one sees how much of the video it is. A press anywhere plays from the nearest entry, because a tick is too small for a finger |
| Phone | A watch view that lists only the marked points | The docked player of spec 006, with "2 of 3" in its row |

## Open questions

- Export details (see [Export](#export)).
- Whether key point pictures earn their place (Auto by default; to be judged in use).
- Whether archiving downloads every video or only those that can't be embedded, given storage and YouTube's terms.

## A possible order of work

A suggestion for splitting this into specs, each small enough for a few iterations. The owner decides the order.

0. **The four layouts and the colour tokens** with today's functions, and the list column: done in spec 004.
1. **Play inside Winnow**: the gist page with the embedded player, the current key point and "Back to now", the phone's watch view and the player
   staying on screen while playing, and the fallback to YouTube for videos that can't be embedded. Fixes problems 1 and 2.
2. **Readable transcript**: paragraphs lined up with key point times, the collapsed transcript row and its setting. Fixes problem 3.
3. **Moving between gists**: resume positions, previous and next gist, keyboard shortcuts.
4. **Marked points only**: the second play button and the marked-points mode.
5. **Settings screen**, as each of the above adds its settings.
6. **Export** (Principle VI).
7. **Archived copies** and **key point pictures**, which both need the video file. Relates to the backlog's `yt-dlp` as a separate
   service.
8. **Papers and articles**, with the backlog's [more kinds of content](../../backlog.md#more-kinds-of-content).

Each spec still needs its acceptance criteria mapped to automated tests (Principle V), including UI behaviour at the phone width.

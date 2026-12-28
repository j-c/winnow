# Research: Playing Videos inside Winnow

**Feature**: [spec.md](./spec.md) | **Plan**: [plan.md](./plan.md)

R1 to R7 rest on trials of 2026-12-27: a small page with YouTube's real player on a desktop (Edge) and a real iPad (Edge and Safari), and a prototype
in Chromium, Firefox and WebKit. The prototype has the four layouts, Winnow's own `place.ts`, and the messages of R1. It was measured with a box in
the place of the player and with the real one, and was then tried on a real Android phone (Edge) and the iPad (Safari). All used freely licensed videos.

## R1. Speaking to the player

**Decision**: Winnow puts YouTube's player into an `iframe` from `www.youtube-nocookie.com` and speaks to it with `postMessage`. It does not load
YouTube's script. The messages are written down in [contracts/player.md](./contracts/player.md), and one file knows them.

**Rationale**: A script runs with all rights of the page that loads it. YouTube's could read gists, ratings and the description of the owner's taste,
and could use the API as the owner, deleting included. FR-032 rules that out. What is in a frame from another server cannot reach the page. The
content security policy then needs one more permission, for a frame, and none for a script.

The script does nothing that Winnow cannot do: it sends and receives these same messages. The prototype started, jumped, paused, went on, stopped and
changed the video in all three engines, and was told of a refused video and of a browser that blocks the start.

**The price**: YouTube documents the script and not the messages.
- Its developer policies say "You must not use undocumented APIs without express permission". By its wording this holds for these messages too. **The
  owner decided on 2026-12-27, knowing this, to keep the messages**, because the script would get all rights of Winnow's page. The documentation says
  so, for others who run Winnow.
- If YouTube changes the messages, Winnow gets no answer and says after 10 seconds that the player could not be loaded, with "Watch on YouTube". No
  gist is affected.

**Alternatives considered**, tried with the real player in the three engines unless it says otherwise:

| Way | Result |
|---|---|
| YouTube's script in Winnow's page | Works. It is the documented way, but FR-032 would have to be relaxed |
| The script in a page of Winnow's own, in a frame that is cut off (`sandbox` without `allow-same-origin`) | The player never gets ready, in any engine: its own frame is cut off as well |
| The same without cutting it off | Not tried, because the script could then reach Winnow's page through the frame around it |
| The script in a page at a second address | Works, and cannot reach Winnow's page. Every deployment would need a second host name or port, with a rule in its proxy |
| A frame without any messages | Not tried. It could start at a moment, but there would be no following, no watched mark and no message for refused videos |

**When to look at this again** (owner, 2026-12-27): when the messages begin to break and that is hard to repair. Then YouTube's script in Winnow's page
is the likely way. It would change:
- `ui/src/player/youtube.ts`, the only file that knows how to speak to the player. The rules for playback and following stay.
- the policy, which would also have to allow scripts from `https://www.youtube.com`
- FR-032, whose second sentence would no longer hold, and what the documentation says about it
- the stand-in of the browser tests, which would have to take the place of the script

## R2. What the player tells, and what is taken from it

**Decision**: Winnow takes the time from the player's messages as they come, and does not calculate between them. Time counts as playback only when the
player says that it plays **and** the video's time went forward by about as much as the clock.

**Rationale**: While a video plays, a message with the time came every 60 to 660 ms in the three engines, mostly every 250 to 300 ms. FR-018 allows a
second. The messages also showed what has to be handled:

| Seen | So |
|---|---|
| Right after a jump, one more message with the old time | The moment that was asked for counts until the player is there, for 3 seconds at most |
| A new video in the same player reports the time 0 first, and then the moment asked for | The time is unknown until that video plays |
| "Loading" between two times, also in the middle of a video | It neither counts as playback nor changes "Now playing" |
| Only every state change names the video, the many small messages do not | Everything is ignored until the player has named the video that was asked for |
| A moment after the end of the video | It starts at the beginning. Key points always lie within the video |

**Alternatives considered**: *Calculating the time between messages from the clock and the speed*: was in the first design. It saves at most two thirds
of a second and would run on when the player has stopped without a message.

## R3. One player for all gists

**Decision**: The first press makes the player. Closing it, the end of a video, and another gist stop and hide it, and the next press gives it another
video. It is removed when the owner goes to another page than the library, and by "Try again".

**Rationale**:
- Safari on the iPad asks for one press inside every *new* player. With one player that is kept, it asked only for the first video. A second gist then
  played 1.4 seconds after the press, and going back to the first one 1.0 second after it. After a reload, or after Settings, Rating or Check, the
  player is new and Safari asks again.
- A player that is there usually plays within a second, a new one within 2 to 4. On the phone, a second gist played 2.1 seconds after the press.
- A frame that gets another address adds an entry to the browser's history, so "Back" would first go through videos. A message does not.
- Nothing is loaded from YouTube before the first press (FR-031).

A hidden player stays connected to YouTube, but it has been told to stop, and it does not learn which gist is open.

**Alternatives considered**: *A new player for each gist*: simpler, but see Safari. *Keeping it on Settings and Rating too*: those pages take the
columns out of the document, and a frame that is taken out loses its content. It would need a place outside all pages, for little.

### On a real Android phone

| Tried in Edge | Seen |
|---|---|
| Three new players | Each played after one press, in 1.9, 2.5 and 3.4 seconds. The browser never asked for a press in the player |
| Three times pressed in an open player | 0.6 and 1.0 seconds, and 3.0 for a jump back over 7 minutes, of which YouTube loaded for 2.6 |
| Another gist, with a button that led there directly | The same player, with one press |
| Six turns while it played, docked and beside | Loaded once, and the video went on |
| Messages with the time | Every 130 to 280 ms |

Twice the page no longer followed when a key point came after a turn. The record does not say whether the owner had scrolled. In 144 imitated turns in
Chromium and WebKit, at six key points and with the browser's bar coming and going, it always followed.

## R4. Where the player stands

**Decision**: The player has one place in the document, `.video-column` in `Columns.vue`, in every layout, and also without an open gist, when it is
hidden. Only styles move it. A second attribute beside the layout, `html[data-player]`, says how it stands:

| `data-player` | When | How |
|---|---|---|
| `column` | Tablet, laptop and desktop, 21:9 | At the top of its column, where the picture is |
| `beside` | Phone layout, wider than high, at least 560 px wide, 308 to 599 px high | Text and player in two halves; the player stays |
| `docked` | Otherwise in the phone layout, from 464 px of height | Under the bar, over the width; the text scrolls below it |
| `above` | Otherwise | At the top of the gist; it scrolls with the text. Pressing a time or "Play video" first brings it into sight ([R12](#r12-youtubes-rules)) |

**Rationale**: A frame that is moved in the document loads anew. With styles alone the frame loaded once through six layouts, hiding and another
video, in all three engines. In Chromium and Firefox the real video was playing while the window was turned, and went on from the same second.

464 px is the height at which bar, a player of 200 px, and its row leave a third for the text (FR-014).

**Measured** (width × height of the picture; "whole" means that the key point that is playing can be read as a whole):

| Window | Place | Player | |
|---|---|---|---|
| 2560 × 1000 | column | 719 × 404 | whole |
| 1440 × 900 | column | 559 × 314 | whole |
| 820 × 700 | column | 373 × 210 | whole |
| 768 × 900 | column | 347 × 200 | whole |
| 700 × 900 | docked | 700 × 394 | whole |
| 700 × 700 | docked | 638 × 359 | whole |
| 360 × 740 | docked | 360 × 203 | whole; text from 312 px on |
| 956 × 440, 740 × 360, 640 × 360 | beside | 478 × 269, 370 × 208, 320 × 200 | whole; player and row in sight |
| 320 × 180 (400% zoom) | above | 200 × 200 | whole |

No layout scrolled sideways.

**What went wrong on the way**: with `:has()` and the element's own `style` as the condition, WebKit put the player below the gist until the window
changed. An own class on `.columns` works. "Beside" needs a size of its own: with the formula for "docked" the player got only 200 px high.

**Alternatives considered**: *A host outside all pages, laid over the reserved place* (004, R8): needs measuring at every scroll and change, and the
player lags behind the text. *Moving the frame*: `moveBefore` keeps its content, but WebKit 27.2 does not have it.

### The row under the player

**Decision**: Picture and player have the same shape and the same row of 52 px under them, from the start. Closed, it has "Play video" and "Watch on
YouTube". Open, it has the hint, "Watch on YouTube" and "Close player".

**Rationale**: Nothing may lie on the player (FR-015), and nothing may move when it starts (FR-011). In the prototype the transcript stood at the same
pixel before and after.

## R5. Keeping the place

**Decision**: `place.ts` stays the only place that scrolls. It learns five things:

| New | For |
|---|---|
| On a phone, the edge is the lower side of the docked player, when there is one | Reading place, and "in sight" |
| The shape includes `data-player` | Turning from docked to beside is found again like another layout |
| `keepOnScreen(block, change)`: does the change and puts the block back at the same height of the screen, or just below the edge | Opening and closing the docked player (FR-013) |
| `isInSight(block)` and `show(block)`: moves as little as needed | Following |
| Says when the *owner* scrolled, and when the place was found in a new shape | Following stops only by the owner, not by a change of layout |

**Rationale**: Measured at 360 × 740 with the real `place.ts`, the same in three engines:

| The pressed key point stood at | After opening | After closing |
|---|---|---|
| 500 px | 500 | 500 |
| 90 px, where the player goes | 312, directly under it | 312 |
| 640 px, only half in sight | 527 or 528, whole | the same |

Without a pressed line, the first block that begins in sight counts, if it can stand at the same height afterwards. Near the top, one above the
picture cannot: when the picture comes back there, the text under it stays and the title moves up. At the very top, one sees the top.

What gets the focus in the text must not be behind the docked player. `scroll-padding` on the page does that as well, but browsers then also scroll
for the player's own buttons, which stand in that margin: a click on "Close player" moved the text by 240 px. So the controls in the text have a
`scroll-margin` instead.

Firefox needs more than that. It does not scroll while a good part of what gets the focus can be seen: a time of which the upper 17 of 44 px were
behind the player stayed there. So after the Tab key Winnow brings it into sight itself, with the same margin.

When the window changes its size, browsers also report scrolling, before the new layout is there. Chromium then stopped following when the window was
turned. So from a change of the *window's* size until two frames later, scrolling does not count as the owner's. If the shape is the same then, it does
after all: the address bar of a phone goes away because the owner scrolls. The first attempt looked at the height that is left for the text instead.
The docked player changes that one too, and the owner's first scroll after opening it was missed.

Browsers keep the place too, WebKit as well by now. Spec 004 switched that off for the columns only. On a phone, WebKit then moved the page first and
Winnow corrected it a second time when a new gist came. It is switched off everywhere now, so that only `place.ts` does it.

Full screen gives the page another shape for a moment. When it was left before the place was found in that, Firefox's own scroll was taken for the
owner's, because the shape was the old one again. So no shape counts from when the place is looked for until it is found. And while a video
fills the screen, the current key point is not shown whole as after turning: nobody sees the page then, and it would come back a little further on.

A place is looked for until nothing has moved for some frames, and held there meanwhile. On a slow computer that takes longer than the next press of
Tab after "Back to now". The browser then showed what got the focus, and Winnow scrolled back. So Tab ends the search, and the place is where the
text stands at that moment.

**Alternatives considered**: *The browser's `scrollIntoView`*: moves every box around it, the page included, and does not know the docked player.

## R6. Following

**Decision**: Two rules in one file without I/O. *Current* is the last entry whose time is at most half a second ahead of the video. *Following* is
whether the current entry is in sight, asked when the owner scrolls and when the first entry becomes current. If it follows, the next current entry is
shown; if not, "Back to now" is.

**Rationale**: Following needs no state of its own that could contradict the screen. In the prototype the page followed four changes of four, did not
move by a pixel while the owner was elsewhere, and followed again after "Back to now", in all three engines. The half second is there because a player
may stop a moment before the time that was asked for, and would then show the key point before.

Nothing is current until the video really plays. So during an advertisement or before the press that Safari wants, nothing claims to be "Now playing".

The page jumps to the next key point and does not slide, for everyone. That is one way less to test, and right for those who want less motion.

"Back to now" floats at the lower edge of the gist in an element that is always there, so it moves nothing when it comes and goes. The prototype's had
no height. At the top of the gist the button then reached over what is above it, and that is the player in a low and narrow window.

## R7. When it cannot be played

**Decision**:

| The player says | Winnow shows |
|---|---|
| 100, 101 or 150 | "YouTube does not play this video here." with "Watch on YouTube". From then on the times of this gist open YouTube |
| Any other error | "The video could not be played." with "Try again" and "Watch on YouTube" |
| Nothing at all for 10 seconds after the press | "The player could not be loaded." with the same two |
| That the browser blocked the start, or it neither plays nor loads 4 seconds after its first message | The hint "Press play in the player." |

**Rationale**: A video that does not exist was answered with 150, the same as one that may not be embedded, so Winnow does not say which it is
(FR-023). Safari reports the blocked start by itself; the 4 seconds are for browsers that do not. A video that YouTube did not start in the sandbox
gave no error at all, only silence after its answer, and got the hint too. Both limits hold only until the video plays: the real player sends
nothing while it is paused, so later silence is no sign of a fault.

153 means that the player was not told which page it is on. It counts as "any other", and the documentation names what a proxy must not change (R9).

## R8. Times

**Decision**: Times stay links to YouTube. An ordinary press, tap or Enter plays in Winnow. With Ctrl, Cmd, Shift, Alt or the middle button the
browser does what it always does, and the video counts as watched at once. The name says what a press does: "Play from 1:00", and after a refusal
"Open on YouTube at 1:00".

**Rationale**: FR-005, and the browser's own menu keeps working on a phone. The transcript has one listener for thousands of lines, which stays so.

**Alternatives considered**: *Buttons with a second small link*: twice as many stops for Tab, and no room at 360 px.

**In the transcript**, the line that a key point led to has the colours for "now" today. It keeps its bar, in the colour of the text, and loses the
yellow, so that yellow in a gist means only "Now playing".

## R9. What a proxy and the browser have to allow

**Decision**: The policy gets `frame-src https://www.youtube-nocookie.com`, and nothing else changes in it. The frame carries
`referrerpolicy="strict-origin-when-cross-origin"` and `allow="autoplay; encrypted-media; fullscreen; picture-in-picture"`.

**Rationale**: The player refuses to play when it is not told the page's address. With its own `referrerpolicy` the frame is safe from a stricter rule
that a proxy adds for the whole page. Three headers of a proxy can still break it, and the documentation names them: a content security policy of its
own without that `frame-src`, a `Permissions-Policy` that forbids `autoplay` or `fullscreen`, and `Cross-Origin-Embedder-Policy`.

**What YouTube learns**, for the documentation: from the first press on, the owner's address on the network, the video, and the name of the server that
Winnow runs on, but not the address of the gist. YouTube's player keeps some data in the browser, less than the ordinary one.

## R10. The number of seconds

**Decision**: `Winnow:WatchedAfterSeconds`, a whole number from 0 to 3600, by default 3. It reaches the page in the first message of the live stream,
beside `heartbeatSeconds` ([contracts/api.md](./contracts/api.md)). The page counts and then uses the request that exists.

**Rationale**: The page has that message before anyone can press play, and it is read again after an update. If it is missing for a moment, the seconds
are counted all the same, and the mark is set when it arrives.

**Alternatives considered**: *An endpoint for settings*: one more request for one number. *Counting on the server*: would mean sending the progress,
which FR-030 does not want stored or known.

## R11. Tests

**Decision**: Browser tests answer the address of YouTube's player with a page of the test project. This **stand-in** speaks the messages that were
recorded from the real one, and does what the test says: play, refuse, block the start, stay silent, jump, end. The tests also count how often it was
loaded. The rules (R2, R6) are pure code and tested without a browser.

**Rationale**: The default tests may not need the network (constitution V). YouTube's player worked in the sandbox on some runs and not on others with
the same video, so it cannot be a test. The stand-in is only as right as the recording, so [quickstart §3](./quickstart.md) has steps by hand with
the real one.

## R12. YouTube's rules

Read on 2026-12-27: "Required Minimum Functionality" (as of 2026-12-03), "Developer Policies" (2026-11-06), and the references of the player.

| Rule | Winnow |
|---|---|
| At least 200 × 200 px, and large enough for the controls; 480 × 270 is recommended | Never less than 200 × 200. On a phone it is as wide as the screen |
| Nothing in front of any part of it | The row is under it. The exceptions of FR-015 are what the owner opens |
| It may start only when more than half of it can be seen | Shown first, then told to play. For `above` this was missing: pressing a time or "Play video" now brings the player into sight |
| One player at a time that starts by itself | There is only one |
| No playback in a player that is not on the page that the owner looks at | A player that is hidden has been stopped |
| It must be told the page's address; `strict-origin-when-cross-origin` is recommended | That is what the frame has (R9) |
| No undocumented interfaces without permission | **Not kept**, by the owner's decision: Winnow speaks to the player with messages that are not documented (R1) |
| Whoever uses the player is bound by YouTube's terms of service, and is told so | The documentation says it and links to them |
| Look up whether a video is made for children, and then do without tracking | Not looked up: it takes a key for another service of YouTube. Winnow does not track, and tells nobody what is played |

## What was not tried

| Open | When it is settled |
|---|---|
| A real iPhone | By hand before the release (quickstart §3) |
| From one gist to the next through the list of a phone, with the real player. Hiding it did not load it again in any engine | By hand (quickstart §3, step 3) |
| Following after a real phone was turned, without scrolling in between | By hand, with the prototype or in step 5 |
| An advertisement: none was shown in any trial. What the player says while one runs is not known | In use. By the rule of R2 it does not count, as long as the video's time stands still |
| The end of a video over messages. That state 0 means "ended" is what YouTube documents for its script | By hand before the release |
| The least height for "beside" (308 px) | Automated tests of US4 |


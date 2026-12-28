# Implementation Plan: Playing Videos inside Winnow

**Branch**: `006-video-player` | **Date**: 2026-12-27 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/006-video-player/spec.md`

## Summary

A press on a time or on "Play video" puts YouTube's player into the video's place, or docks it under the bar on a phone, and plays from there. The
key point that is playing is highlighted and kept in sight. After more than 3 seconds of playback the video counts as watched.

The player is a frame from YouTube's address that stores less about the viewer. Winnow speaks to it with messages and does not load YouTube's script,
because that would run with all rights of Winnow's page. There is one player, it has one place in the document, and only styles move it, so it is
never loaded twice.

Almost all of this is in the web interface. The server gets one setting, one field in its first live message, and one permission in its policy.

The two uncertain parts were tried first ([research.md](./research.md)): speaking to the real player without its script, and docking and following
together with Winnow's own place keeping. Both work in Chromium, Firefox and WebKit, on a real Android phone, and in Safari on a real iPad. A real
iPhone has not been tried.

## Technical Context

**Language/Version**: C# 14 / .NET 10; TypeScript 5.9 and Vue 3.5

**Primary Dependencies**: no new ones. YouTube's embedded player, from the first press on

**Storage**: nothing new, no migration

**Testing**: xUnit v3, WebApplicationFactory, Vitest, and Playwright for .NET in Chromium, Firefox and WebKit, with a stand-in for YouTube's player.
The real player only by hand

**Target Platform**: Linux container on Docker Swarm, one replica. Browsers as in spec 004

**Project Type**: Web application: JSON API and single-page app in one deployable

**Performance Goals**: from a press to the moment of the video in 5 seconds for the first one, in 1 second with an open player, or 3 when YouTube has
to load that part (SC-002). The highlight at most 1 second late (SC-003). In the trials: 1.9 to 3.9 s; mostly 0.4 to 1.0 s, once 3.0 s; and a message
with the time at least every 0.7 s

**Constraints**: the player is never moved in the document; nothing lies on it; at least 200 × 200 px; nothing from YouTube but pictures before the
first press; `place.ts` stays the only place that scrolls

**Scale/Scope**: one owner, one player in a window; gists with up to some dozen key points, transcripts with thousands of lines

**LLM tasks**: none

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-checked after Phase 1 design.*

| Principle | Status | How the plan complies |
|---|---|---|
| I. Spec-Driven Development | ✅ | The spec was made more exact where planning showed gaps (see below). Plan → tasks → implement |
| II. Simplicity & YAGNI (Single User) | ✅ | No new service, dependency, table or endpoint. No calculation of the time between messages, no player outside the library |
| III. Provider-Agnostic LLM Access | ✅ | No model is used |
| IV. Faithful Gists | ✅ | Gists do not change. Every time still leads to its moment, now with less effort |
| V. Tested Core, Faked Models | ✅ | Each acceptance scenario gets a named test ([quickstart §2](./quickstart.md)). The rules are pure code. No test needs YouTube |
| VI. Owner's Data, Owner's Secrets | ✅ | YouTube's code cannot reach Winnow's page. Playback is neither stored nor sent to the server. The documentation says what YouTube learns |
| Tech constraints: mobile-first | ✅ | The docked player was tried from 360 px up, and at 400% zoom |
| Tech constraints: long work does not block | ✅ | There is none |
| Tech constraints: LLM plans state tasks, no cost estimates | ✅ | None are used |

**Post-design re-check**: passes. No exception is needed.

**Check of the finished feature (2026-12-28)**: passes. All 37 acceptance scenarios have a test with their number in its name. No package, table,
migration or endpoint was added, and nothing new is stored, so what is kept stays exportable as before. The API got one field, the number of seconds
after which a video counts as watched. How far something was played never leaves the page, and a test looks at every request for it. No test needs
YouTube, and all examples are invented.

**Built differently from the plan**

- **Only Winnow keeps the place, on a phone as well.** The plan left the browsers' own way of doing it switched on there, as it was in spec 004. WebKit
  then moved the page twice when a gist got longer ([R5](./research.md#r5-keeping-the-place)). It is switched off in the whole interface now.
- **"Back to now" stands in a strip of constant height at the end of the gist**, and not in one without height, where it reached over what stands above
  the gist ([R6](./research.md#r6-following)).
- **`player.ts` does not know the API.** `Player.vue` hands it the number of seconds and what marks a video as watched, so that the rules can be
  tested without a page.
- **WebKit and Firefox write an error into their console** for the first messages to a player that has not loaded yet. It does no harm
  ([the contract](./contracts/player.md) says why), and the browser tests let only this one through.

**What planning changed in the spec**: a docked player is as wide as the window only where a third of the height is left for the text (FR-012). An
open player may take 3 seconds instead of 1 when YouTube has to load a part first, as the owner decided (SC-002). In a low and narrow window the
player stands at the top of the gist and not in the picture's place, because it cannot be moved in the document (FR-014). The assumptions now say that
the browsers for automated tests do play some of YouTube's videos, and what was seen with one kept player.

## Design in short

**A press on a time**: if this video is open, the player gets "go there" and "play". Otherwise the page first keeps the pressed line where it is on the
screen while the player appears. Then the player that exists gets the new video, or the first one is made.

**Messages** ([contracts/player.md](./contracts/player.md)): `youtube.ts` makes the frame, checks where a message comes from, and turns it into what
it means. `playback.ts` makes phase, time and played seconds of that, by the rules of [data-model.md](./data-model.md). `player.ts` holds the one
player, its limits of 10 and 4 seconds, and sets the watched mark.

**Following**: `following.ts` says which entry is current. `GistPage` asks `place.ts` whether it is in sight and lets it show the next one.

**Place in the document**: `.video-column` is there as long as the library is, in every layout, and is not made anew for each gist. `Player.vue` in it
draws picture or player and the row. Without an open gist it is hidden. That matters on a phone, where the way from one gist to the next leads through
the list: if the column went away there, every gist would get a new player, and Safari would ask for a press each time. On a phone it is also hidden
until something is played, and the gist has its own picture as today.

**Leaving**: another gist, and on a phone the list, stops and hides the player. Settings, Rating, Check and the sign-in take the columns out of the
document; before that, the player is removed.

### One place for each rule

| Rule | Place |
|---|---|
| What YouTube's messages mean | `ui/src/player/youtube.ts` |
| What counts as playback, and what the time is | `ui/src/player/playback.ts`, without I/O |
| That there is one player, and when it is made and removed | `ui/src/player/player.ts` |
| Which entry is current | `ui/src/gist/following.ts`, without I/O |
| Every scroll position, and what is in sight | `ui/src/layout/place.ts` |
| Where the player stands | `ui/src/layout/layout.ts` (which case), `Columns.vue` (styles) |
| What a press on a time does | one function, used by `TimeLink.vue` and the transcript |

## Project Structure

### Documentation (this feature)

```text
specs/006-video-player/
├── spec.md
├── plan.md                        # This file
├── research.md                    # Decisions and trials
├── data-model.md                  # Phases, playback, following
├── quickstart.md
├── contracts/
│   ├── player.md                  # Messages of YouTube's player, and the stand-in
│   ├── ui.md
│   ├── api.md
│   └── configuration.md
├── checklists/
│   └── requirements.md
└── tasks.md                       # Made by /speckit-tasks
```

### Source Code (repository root)

```text
src/Winnow.Infrastructure/Configuration/WinnowOptions.cs   # WatchedAfterSeconds and its check
src/Winnow.Web/
├── Shell.cs                       # frame-src
├── Api/Contracts/Dtos.cs          # Ready
└── Events/LiveEventsEndpoint.cs
ui/src/player/                     # new: youtube.ts, playback.ts, player.ts, Player.vue (takes the place of gist/VideoPlace.vue)
ui/src/gist/
├── following.ts, BackToNow.vue    # new
├── TimeLink.vue                   # new: a time that plays
├── VideoLink.vue, opened.ts       # "Watch on YouTube": pauses, too
├── VideoPicture.vue               # With the row
├── Moments.vue, Transcript.vue    # Times; the current entry; colour of the marked line
└── GistPage.vue                   # Following, the phone's picture
ui/src/layout/                     # place.ts, layout.ts, Columns.vue
ui/src/api/live.ts                 # Keeps the number of seconds
tests/Winnow.E2E.Tests/Player/     # new: the stand-in; tests of each story
tests/Winnow.E2E.Tests/Interface/  # New states in EveryStateTest; what today's tests expect of times and of the picture
tests/                             # The rest in the projects that exist
```

**Structure Decision**: The existing projects stay as they are. The player gets a folder of its own in the interface, because it is the only part that
speaks to a server other than Winnow's.

## Order of work

| Step | Content | Done when |
|---|---|---|
| 1. Base | Setting, field in `Ready` with `openapi.yaml`, policy; `youtube.ts`, `playback.ts`; the stand-in | Unit tests of the rules pass; the stand-in plays, refuses and blocks in three engines |
| 2. US1 | One place in the document, picture with its row, player, times, one player for all gists | Its scenarios pass, and nothing moves on starting |
| 3. US2 | `data-player`, docked, `keepOnScreen` | Its scenarios and SC-006 pass |
| 4. US3 | `following.ts`, `show` and `isInSight`, highlight, "Back to now" | Its scenarios and SC-003 pass |
| 5. US4 | Beside and above, finding the place after turning | Its scenarios and SC-004 pass |
| 6. US5, US6 | Messages, hint, "Try again", times after a refusal; watched mark | Their scenarios, SC-007 and SC-008 pass |
| 7. Finish | Accessibility in every state, documents, notes in earlier specs, real devices | [Quickstart](./quickstart.md) passes as a whole |

The real player is tried again after step 2 on a desktop, and after step 3 on a phone and an iPad, because a surprise there would change most.

**Documents to change**: `README.md`; `docs/configuration.md`, `docs/deployment.md`, `deploy/examples/traefik/README.md`; `openapi.yaml` in 001; notes
in 003 (FR-005a) and 004 (FR-007, FR-013, FR-020, User Story 2 scenario 9, research R8 and R14, `contracts/ui.md`); `docs/backlog.md`.

## Risks

| Risk | What we do |
|---|---|
| YouTube changes its messages, which it does not document, or objects to their use | One file knows them. Without an answer Winnow says so after 10 seconds and offers YouTube. If that is hard to repair, the owner decides again, and YouTube's script in the page is the likely way ([R1](./research.md#r1-speaking-to-the-player)) |
| The docked player behaves differently on a real phone, for example when the browser's bar hides | A trial on a phone after step 3, before following is built on it |
| Safari wants a press in every new player | Accepted by the owner. With the one player that is kept, it is only the first video. The hint covers it |
| The stand-in is wrong where the real player was not recorded: advertisements, the end | Steps by hand before the release. The rule for playback needs only that the time stands still |
| An advertisement reports a time that goes forward | It would count as playback, and the wrong key point could be highlighted while it runs. Watched for by hand; if so, state and length tell them apart |
| YouTube's rules change after 2026-12-27 | Looked at again before the release (quickstart §3, step 12) |
| Changing `place.ts` breaks the reading place of spec 004 | Its tests stay as they are and have to pass at every step |
| A proxy in front of Winnow blocks the player | The documentation names the three headers. The message with "Watch on YouTube" shows up in any case |

## Complexity Tracking

| Addition | Why needed | Simpler alternative rejected because |
|---|---|---|
| Speaking to the player with messages that are not documented, against the wording of YouTube's policies | YouTube's script would run with all rights of Winnow's page (FR-032). Decided by the owner on 2026-12-27 | Loading the script: documented, but it could read and change everything the owner can. On a second address: more work for every deployment |
| One player that outlives a gist | Safari asks for a press in every new player; "Back" would lead through videos | A new player for each gist: less state, but both of these |
| A second attribute for the layout, with four cases | Phones have three different places for a player, and the layouts of 004 do not tell them apart | Docked only: leaves no text on a phone on its side |

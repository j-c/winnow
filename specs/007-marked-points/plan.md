# Implementation Plan: Play Only the Marked Points

**Branch**: `007-marked-points` | **Date**: 2026-12-29 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/007-marked-points/spec.md`

## Summary

"Play the 3 marked points · 4 min" plays the parts that a Skim marks, one after the other. A switch, "Previous" and "Next" stand under the player, and
a strip shows where the parts are. The transcript is highlighted and followed like the key points.

All of it is in the web interface. The API already gives every time, mark and filler that is needed, and the player of spec 006 can already be sent to
a moment. New are a rule for when a part is over, a rule for whether the owner moved the video, and a second place that follows.

The uncertain parts were tried first ([research.md](./research.md)): how exactly a part ends, also with YouTube's real player; telling the end of a
part from a move by hand; room for the controls from 320 px up; and following a transcript of three hours. Not tried: following the transcript on a
phone.

## Technical Context

**Language/Version**: TypeScript 5.9 and Vue 3.5. C# 14 / .NET 10 for the browser tests only

**Primary Dependencies**: no new ones

**Storage**: nothing new, no migration

**Testing**: Vitest for the rules; Playwright for .NET in Chromium, Firefox and WebKit with the stand-in of spec 006. The real player only by hand

**Target Platform**: browsers as in spec 004

**Project Type**: Web application: JSON API and single-page app in one deployable. Only the second changes

**Performance Goals**: a part is left at most 1 second after its end, and the next one plays within 1 second, or 3 when YouTube has to load it
(SC-002). In the trials: 0.27 s at most, and 0.4 to 0.9 s. The right line at most 1 second late, also in three hours of transcript, and a press
answered at most 0.1 s later than without a video (SC-006)

**Constraints**: those of 006: the player never moves in the document, nothing lies on it, at least 200 × 200 px, `place.ts` stays the only place that
scrolls. In columns, nothing moves by a pixel when a video starts, ends or is switched

**Scale/Scope**: up to 12 key points and 12 additions in a gist; transcripts of up to about 8,000 lines

**LLM tasks**: none

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-checked after Phase 1 design.*

| Principle | Status | How the plan complies |
|---|---|---|
| I. Spec-Driven Development | ✅ | The spec was made more exact where the trial showed gaps (see below). Plan → tasks → implement |
| II. Simplicity & YAGNI (Single User) | ✅ | No new service, dependency, table, endpoint or setting. No timer between the player's messages |
| III. Provider-Agnostic LLM Access | ✅ | No model is used |
| IV. Faithful Gists | ✅ | Gists do not change. The parts come from times that the gist already has, and each time still leads to its moment |
| V. Tested Core, Faked Models | ✅ | Each acceptance scenario gets a named test ([quickstart §2](./quickstart.md)). The rules are pure code. No test needs YouTube |
| VI. Owner's Data, Owner's Secrets | ✅ | Which way was chosen and what was played is neither stored nor sent. What is stored stays exportable as before; export stays in the backlog. Examples are invented |
| Tech constraints: mobile-first | ✅ | The row of a phone was measured first, from 320 px and at 400% zoom |
| Tech constraints: long work does not block | ✅ | There is none. Drawing 8,000 lines is measured |
| Tech constraints: LLM plans state tasks, no cost estimates | ✅ | None are used |

**Post-design re-check**: passes. No exception is needed.

**Check of the finished feature** (2026-12-29): passes. Nothing in `src/` changed, and there is no new dependency, setting, endpoint or stored value
(II, VI). Each of the 32 acceptance scenarios has a test with its name (V). A test looks at what Winnow is told while the marked points play: only the
watched mark, as before (VI). Where building showed that the spec said too little, the spec was changed first (I), as listed here.

**What building changed in the spec**

- In a window too low for four lines under the video, the line that is spoken stands at the top, with as many after it as fit (FR-021).
- That the transcript goes along when a video starts also replaces 006 FR-011, which was missing in the list of what changes. Two tests of 006
  expected the old behaviour and were changed.
- Columns from 470 px have one row under the video and not two, after the owner tried it ([R4](./research.md#r4-the-strip-and-the-row-under-the-video)).
- At the very top of a phone's page, the room of one row stays empty under the docked player. Otherwise the text would move when a video with marked
  points is opened ([contracts/ui.md](./contracts/ui.md)).

**What planning changed in the spec**

- A press on a marked part of the strip plays that part, and not the nearest entry. Near the end of a long part that would have been the next key
  point (FR-015, [R5](./research.md#r5-pressing-the-strip)).
- In low windows of a phone the strip is left out while the player is open. Otherwise phones that have a docked player today would lose it (FR-013,
  [R4](./research.md#r4-the-strip-and-the-row-under-the-video)).
- Where there is little room, words are shortened for the eye and stay whole for screen readers (FR-002, FR-008).
- The second within which a part has to end is one of the clock, also at double speed (FR-005).
- The transcript goes along with everything that sends the video somewhere, not only with a pressed time (FR-021).

**What `/speckit-analyze` changed in it**

- "Previous" goes by where the video is in the part, and not by how long the part has played (FR-012a). Otherwise a press right after a time in the
  middle of a part would go to the part before.
- A page of a phone that follows the transcript goes along with "Next" too (FR-023).
- There is no strip without a known length of the video (FR-013), and "no slower" has a number (SC-006).

## Design in short

**Parts** (`marked.ts`): from a gist, the list of its marked parts, which one a time is in, and how long they take. Without I/O.

**Playing them**: `playback.ts` also says whether the owner has moved the video since the last message. `player.ts` holds the part that plays, or
none. After each message it asks: inside a part, moved by the owner, or over? A part can only be over once the video has been in it. If it is over, it
sends the player to the next part. It does not go through `play()`, because that first brings the player into sight, and Winnow must not scroll by
itself for this.

`player.ts` still knows neither the API nor gists: `Player.vue` hands it the parts, as it does with the number of seconds, and tells it when they
change.

**Under the video**: `Timeline.vue` is the strip, used by the picture and by the player. (`library/Strip.vue` is already something else.)
`PlayRow.vue` is the switch with "Previous" and "Next". The height of all that is under the video is one number in the styles, from which the size of
the docked player and the margin for the focus follow.

**Following**: what `GistPage.vue` does today for the key points becomes `follow.ts`, which the transcript's column uses as well. It asks `place.ts`
for what is in sight, and how to bring it there. On a phone `GistPage.vue` has both, and FR-023 decides between them.

### One place for each rule

| Rule | Place |
|---|---|
| Where a part begins and ends, and how long all take | `ui/src/player/marked.ts`, without I/O |
| Whether the owner has moved the video | `ui/src/player/playback.ts`, without I/O |
| Which part plays, and when the next one begins | `ui/src/player/player.ts` |
| Which entry or line is current | `ui/src/gist/following.ts`, without I/O |
| Whether one follows, and "Back to now" | `ui/src/gist/follow.ts` |
| Every scroll position, and what is in sight | `ui/src/layout/place.ts` |
| What the strip shows, and what a press on it means | `ui/src/gist/Timeline.vue`; the second in `marked.ts` |

## Project Structure

### Documentation (this feature)

```text
specs/007-marked-points/
├── spec.md
├── plan.md                        # This file
├── research.md                    # Decisions and trials
├── data-model.md                  # Parts, way of playing, current line
├── quickstart.md
├── contracts/
│   └── ui.md
├── checklists/
│   └── requirements.md
└── tasks.md                       # Made by /speckit-tasks
```

### Source Code (repository root)

```text
ui/src/player/
├── marked.ts                      # new
├── playback.ts, player.ts         # Moved by the owner; the part that plays
├── PlayRow.vue                    # new: switch, "Previous", "Next"
└── Player.vue                     # Strip and rows; hands over the parts
ui/src/gist/
├── Timeline.vue                   # new: the strip
├── follow.ts                      # new: taken out of GistPage.vue
├── following.ts                   # The end of the part that plays
├── VideoPicture.vue, VideoLink.vue # Second button; heights; short words
├── Transcript.vue                 # The current line
├── TranscriptColumn.vue           # Follows; its own "Back to now"
└── GistPage.vue                   # On a phone, key points or transcript
ui/src/layout/                     # place.ts (showAhead), Columns.vue (heights)
ui/tests/                          # marked, playback, player, following, place
tests/Winnow.E2E.Tests/Marked/     # new: tests of each story
tests/Winnow.E2E.Tests/Player/     # The stand-in: silence, slow jumps, what was played; heights that changed
tests/Winnow.E2E.Tests/Interface/  # New states in EveryStateTest
```

**Structure Decision**: The existing folders stay. Nothing in `src/` changes.

## Order of work

| Step | Content | Done when |
|---|---|---|
| 1. Base | `marked.ts`; "moved by the owner" in `playback.ts`; the stand-in learns what [R7](./research.md#r7-tests) says; heights under the video as one number | Unit tests pass, and every test of 004 and 006 still does |
| 2. US1 and US2 | Second button, the part in `player.ts`, `PlayRow.vue`, the highlight | Their scenarios, SC-001 to SC-004 pass |
| 3. US3 | `Timeline.vue` in both places, low windows | Its scenarios and SC-005 pass; nothing moves in columns |
| 4. US4, columns | `follow.ts` taken out without a change, then `showAhead`, the current line, the column | Its scenarios for columns and SC-006 pass |
| 5. US4, phone | FR-023 | Its scenarios on a phone pass |
| 6. Finish | Accessibility in every state, documents, notes in earlier specs, real devices | [Quickstart](./quickstart.md) passes as a whole |

US1 and US2 are one step, because a video that jumps by itself needs a way to stop that. After step 2 the real player is tried on a desktop and a
phone, because parts that lie far apart could not be tried here.

**Documents to change**: notes in 006 (FR-003, FR-011, FR-020 to FR-022, FR-037, `data-model.md`, `contracts/ui.md`, `contracts/player.md`);
`docs/backlog.md`; `docs/design/interface-redesign/README.md` (what was built differently); `README.md` ("Plays beside the gist").

## Risks

| Risk | What we do |
|---|---|
| An advertisement within a part reports its own time | Winnow then takes it for a move and plays the whole video, which one can see and undo. Watched for by hand ([R2](./research.md#r2-the-end-of-a-part-or-the-owners-own-move)) |
| YouTube takes long to load a part that is far away | Measured by hand after step 2. The highlight is on the next point meanwhile, and the player shows that it loads |
| Following the transcript on a phone feels restless, or fights with the key points | Built last, on its own. If it does not work well, it can be left out without touching the rest, and the owner decides. FR-023 and US4-S5 and S6 are then changed in the spec first |
| A real transcript has more lines than was tried | Test with 8,000. If it is slow, the highlight is set on two lines directly |
| The fonts of real phones need more room than was measured | Limits with room to spare; a look on the owner's phone before the release |
| Changing the heights breaks the docked player of 006 | Step 1 changes them first, and its tests have to pass at every step |

## Complexity Tracking

No violation, and nothing that needs a reason of its own.

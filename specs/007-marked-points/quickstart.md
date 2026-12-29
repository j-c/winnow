# Quickstart & Validation: Playing Only the Marked Points

How to check that feature 007 works. Set-up is as in the [quickstart of spec 006](../006-video-player/quickstart.md). Shapes and states are in
[contracts/ui.md](./contracts/ui.md) and [data-model.md](./data-model.md).

## 1. What you need in addition

For the automated tests nothing. By hand: a browser that reaches YouTube, a phone, and a Skim whose parts lie several minutes apart. For tests that
anyone may see, use a freely licensed video and an invented gist (FR-029).

## 2. Automated tests (no network, no YouTube)

```bash
scripts/build-ui.sh
scripts/run-tests.sh          # everything, all three engines; nothing may be skipped
npm test --prefix ui
scripts/lint.sh
scripts/container-smoke-test.sh
```

Every acceptance scenario has a test named after its story and number. These must be among them, because a mistake would be hard to notice:

| Test | Requirement |
|---|---|
| Parts of a gist: marks on key points and additions, filler before the next entry, same time twice, no end, no additions at all | FR-004 |
| Minutes: 59 and 60 seconds, 89 and 90, unknown length | FR-002, SC-003 |
| One press plays all parts, with no moment outside of them for longer than a second | FR-003, FR-005, SC-001, SC-002 |
| Two parts that touch: no command to the player between them | FR-005 |
| The last part ends before the end of the video, and with it: closed, picture and both buttons | FR-006 |
| The entry after a part is never the current one, in the list and on the strip | FR-018 |
| Every row of the table "Way of playing", in three engines, playing and paused | FR-007 to FR-012a, SC-004 |
| "Next" three times quickly; "Previous" at 2 and at 4 seconds, and right after a press of a time in the middle of a part | FR-012a |
| The whole video plays through marked parts, and gets other ones meanwhile: it stays the whole video | FR-010, FR-024 |
| Messages stay away for 5 seconds over the end of a part, and over a whole part of 3 seconds: the next one plays, and the marked points stay chosen | R2 |
| A jump that takes 5 seconds, while the player still says the old time: no part is skipped | R2 |
| The owner moves 5 seconds ahead over the end of a part: whole video | FR-009 |
| Loaded once through all switches, parts and layouts | FR-012 |
| A new suggestion while it plays: other marks, no marks, the same marks. The player gets no command | FR-024 |
| "Try again" after a failure in the second part goes on with the marked points | FR-012 |
| Player, transcript, list and gist at the same pixel: closed, marked, whole, ended, at 768, 820, 1440 and 3440 px | FR-017 |
| Docked at 360 × 740 and 360 × 480, beside at 740 × 360 and 640 × 320, above at 320 × 180: nothing lies on the player, a third is left for the text, all controls whole | FR-013, FR-017 |
| The strip: pressed at the beginning, near the end and between parts | FR-015, SC-005 |
| Gist without marked points: no switch, no second button, the row as in 006 | FR-001, SC-007 |
| Transcript: 20 lines followed with the next three in sight, and moved less often than every line; then scrolled away with not a pixel moved | FR-021, FR-022 |
| The gist does not move for the transcript, nor the transcript for the gist | FR-022 |
| Phone, transcript open: follows the key points, the transcript, or nothing, by what is in sight, also with "Next"; one "Back to now" | FR-023 |
| 8,000 lines: a press is answered at most 0.1 s later while it follows than while no video is open | SC-006 |
| No request to Winnow says what was played | FR-025 |
| Accessibility check with marked points playing, paused, ended, and whole; light and dark; Tab through all controls | FR-026, SC-008 |

The tests of 004 and 006 stay as they are, except where [contracts/ui.md](./contracts/ui.md) changes what they expect.

## 3. By hand, with YouTube's real player, once before the release

| # | Do | Expect |
|---|---|---|
| 1 | Press "Play the N marked points" on a desktop and touch nothing | All parts, one after the other; then the picture |
| 2 | Take the time from the end of a part to the next one, when it lies minutes away | Within 3 seconds |
| 3 | The same on a phone, and in Safari | The same. In Safari one press in the player at the beginning, and none between the parts |
| 4 | Move the video with the player's own controls, within a part and out of it | The marked points stay chosen, then the whole video |
| 5 | Choose double speed in the player | The parts end where they should |
| 6 | Go to another window during a part, and come back after its end | The next part plays or has played |
| 7 | Full screen with the player's own button, over the end of a part | The next part plays, still in full screen |
| 8 | Read along in the transcript for two minutes | One can always read on, and it is not restless |
| 9 | Phone: open the transcript, scroll to the current line, read along | The page stays with the transcript |
| 10 | If an advertisement comes | Write down what the player said and whether "Whole video" was chosen |
| 11 | Take the time of all parts at normal speed, without loading, and compare it with the button | At most 1 minute apart (SC-003) |

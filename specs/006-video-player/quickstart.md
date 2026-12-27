# Quickstart & Validation: Playing Videos inside Winnow

How to check that feature 006 works. Set-up is as in the quickstarts of [spec 001](../001-youtube-gist/quickstart.md) and
[spec 004](../004-interface-rearchitecture/quickstart.md). Shapes and states are in [contracts/](./contracts/) and [data-model.md](./data-model.md).

## 1. What you need in addition

For the automated tests nothing. By hand: a browser that reaches YouTube, a phone, and an iPad or iPhone for Safari. For tests that anyone may see,
use a freely licensed video and an invented gist (FR-039).

## 2. Automated tests (no network, no YouTube)

```bash
scripts/build-ui.sh
scripts/run-tests.sh          # everything, all three engines; nothing may be skipped
npm test --prefix ui
scripts/lint.sh
scripts/container-smoke-test.sh
```

Every acceptance scenario has a test named after its story and number. YouTube's player is a stand-in
([contracts/player.md](./contracts/player.md#the-stand-in-for-tests)). These must be among them, because a mistake would be hard to notice:

| Test | Requirement |
|---|---|
| Every page and every state of a gist without a press: requests only to Winnow and the pictures | FR-031, SC-005 |
| The policy allows the player's address as a frame, and still no script from elsewhere | FR-032 |
| A message from another window or origin, and one that makes no sense, change nothing | FR-032 |
| Through all four layouts, docked, beside and above, and back: loaded once, time never goes back, paused stays paused | FR-016, SC-004 |
| Docked at 360 × 740, from the first, a middle and the last key point: the pressed one is whole; after closing the text is within one line | SC-006 |
| The transcript, list and gist stand at the same pixel before and after starting, in the layouts with columns | FR-011 |
| The player is at least 200 × 200 px and nothing lies on it, in each layout, at 320 × 180 too | FR-015 |
| Beside at 308 px of height: player and row are whole | FR-014 |
| Above at 320 × 180: a time far down, and "Play video", bring the player into sight before it is told to play | FR-014 |
| Following: five changes in sight, then scrolled away with not a pixel moved, "Back to now", and following again | FR-019, FR-020 |
| Turning a phone does not count as scrolling away | FR-020, US4 |
| One single long scroll directly after the player was docked does | FR-020 |
| Another gist chosen before the player has answered: nothing plays | Edge case |
| A second gist plays in the same player, and an old message of the first one changes nothing | FR-007 |
| "Back" of the browser after playing in three gists leads through the gists only | FR-007 |
| On a phone, from gist to list to gist: the same player, loaded once | FR-007, R3 |
| Paused for longer than 10 seconds: still paused, no message | US2, FR-024 |
| 3 seconds or less: no mark. More: one request. Loading, pause, jump, and a video that stands still do not count | FR-027, SC-008 |
| Double speed: 4 seconds of video in 2 seconds are 2 | FR-027 |
| No number of seconds yet: the mark is set when it arrives | R10 |
| 0, 3600; −1, 3601 and words stop the start and name the setting | FR-028 |
| 100, 101 and 150, another error, no answer: the right message, and "Try again" starts anew | FR-023 to FR-025 |
| Every kind of press on a time, with keyboard and mouse, before and after a refusal | FR-005, FR-025 |
| Accessibility check while it plays, is paused, refused and failed, light and dark | SC-009 |

## 3. By hand, with YouTube's real player, once before the release

On a desktop, an iPad or iPhone with Safari, and an Android phone if there is one.

| # | Do | Expect |
|---|---|---|
| 1 | Open a gist, press the time of a key point | It plays from there within 5 seconds. In Safari a hint, and one press in the player |
| 2 | Press another time, also while it is paused | Within a second it plays from there, or within 3 when YouTube has to load that part |
| 3 | Close, choose a second gist (on a phone through the list), press a time | It plays, in Safari too without another press in the player |
| 4 | Let it run over three key points; scroll away; "Back to now" | The highlight is right, the page follows, stops, and follows again |
| 5 | Phone: scroll while it plays, turn it, turn it back | The player stays in sight, and the video goes on |
| 6 | Phone: full screen with the player's own button, and back | The gist is where it was |
| 7 | Jump to the last seconds with the player's own controls | At the end the picture is back, with no proposals of YouTube |
| 8 | A video whose maker does not allow embedding | The message, and one press to YouTube at that moment |
| 9 | Play less than 3 seconds of one video, 5 seconds of another; look at the ratings | Only the second has the mark |
| 10 | Through the real proxy, signed in | As in 1 |
| 11 | If an advertisement comes | Nothing says "Now playing" while it runs; write down what happened |
| 12 | Look whether YouTube's rules are newer than those of [research R12](./research.md#r12-youtubes-rules) | Nothing contradicts [contracts/ui.md](./contracts/ui.md) |
| 13 | Phone: go to another app or lock it while a video plays, and come back after the next key point | The highlight is right at once. Whether the sound went on is up to the browser |

# Contract: Messages to and from YouTube's Player

Recorded from the real player on 2026-12-27 in Chromium, Firefox and WebKit ([research R1, R2](../research.md)). YouTube does not document them. The
interface has one file that knows them, and the stand-in of the browser tests speaks the same.

## The frame

- Address: `https://www.youtube-nocookie.com/embed/{videoId}` with `enablejsapi=1`, `autoplay=1`, `playsinline=1`, `rel=0`, `start={seconds}` and
  `origin={Winnow's own origin}`
- `title="Video player"`, `allow="autoplay; encrypted-media; fullscreen; picture-in-picture"`,
  `referrerpolicy="strict-origin-when-cross-origin"`
- Made at the first press, never before

## Winnow to the player

JSON as text, to the origin `https://www.youtube-nocookie.com` and never to `*`. Each has `"id": 1` and `"channel": "widget"`.

| Message | When |
|---|---|
| `{"event":"listening"}` | Every 250 ms until the first answer |
| `{"event":"command","func":"addEventListener","args":["onStateChange"]}` | After the first answer. The same for `onError` and `onAutoplayBlocked` |
| `… "func":"seekTo","args":[seconds,true]`, then `"playVideo"` | A time is pressed while the video is open. Before the first answer: right after it |
| `… "func":"loadVideoById","args":[{"videoId":…,"startSeconds":…}]` | Something is played in a player that was closed |
| `… "func":"pauseVideo"` | YouTube is opened |
| `… "func":"stopVideo"` | Closed, ended, or another gist |

## The player to Winnow

Only messages whose `source` is the frame's window and whose `origin` is `https://www.youtube-nocookie.com` are read. JSON as text. Whatever cannot be
read or is not named here is ignored.

| `event` | `info` | Meaning |
|---|---|---|
| `initialDelivery`, `infoDelivery` | Any part of `playerState`, `currentTime`, `playbackRate`, `videoData.video_id` and others | What has changed. While it plays, `currentTime` every 60 to 660 ms |
| `onReady` | – | It can take commands |
| `onStateChange` | Number | −1 not started, 0 ended, 1 plays, 2 paused, 3 loading, 5 ready |
| `onError` | Number | 100, 101, 150: refused. 2, 5, 153 and any other: failed |
| `onAutoplayBlocked` | – | The browser wants a press in the player |

Every message with `playerState` also names the video; the short ones with the time do not.

**Seen after a jump to 70 while it played at 34**: one message with 34.35, then state 3 with 70.00, then state 1.

**Seen after another video in the same player**: state −1 with 0.00, state 3 with 0.00, state −1 and 3 with the moment asked for, state 1.

**On the way there** state 2 with 0.00 can come as well, and the messages with these states already name the new video. So in `starting` a pause means
nothing.

**Seen after `stopVideo`**: state −1 with 0.00, then state 5.

**Seen for a video that is not there** (2026-12-28): `initialDelivery` that names it, `onReady`, then `onError` with 150 after 1.6 seconds. The same
player afterwards plays another video.

**Seen after a jump that was sent right after the first answer** (2026-12-28): state −1 with the moment of the jump and not the one in the address.

**The first answer** comes 0.8 to 1.4 seconds before the frame tells that it has loaded, so the greeting begins at once. Until the player is there, the
greeting meets an empty frame, and WebKit writes that into its console as an error, and so does Firefox on a slow computer. It is none.

## The stand-in for tests

A page of the test project, given for every address under `/embed/`, but only to a test that asks for it. In every other test, a request to the
player's address is a fault, so that a player that loads unasked is noticed anywhere.

It answers as above, runs in real time from the moment asked for, and sends nothing while it is paused. The test can tell it to: refuse with a number,
fail, block the start until it is pressed, never answer, jump, pause, change the speed, stand still while it says that it plays (as an advertisement
might), and end. It records each time it is loaded and each command. *Since [spec 007](../../007-marked-points/research.md#r7-tests) it can also say
nothing for some seconds while it plays on, and take some seconds for a jump, and it records which stretches of the video it has played.*

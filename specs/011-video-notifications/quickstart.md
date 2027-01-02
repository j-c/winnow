# Quickstart & Validation: Be Told When a Gist Is Ready

How to check that feature 011 works. Shapes and words are in the [contracts](./contracts) and the [data model](./data-model.md). Use freely licensed
videos for everything that others may see.

## 1. The trial on the phone, before the rest is built

After step 3 of the [plan](./plan.md#order-of-work). It needs an Android phone with Chrome, and a copy of the branch with data of its own, at an address
with https that only answers in a private network or through its VPN. The copy can start empty. Only builds of `main` are published, so its image is
built from the branch with `scripts/build-image.sh`.

Before the trial, time five shares from the YouTube app to the Winnow of today, for row 7: from the press on Winnow in the share menu until the library
shows the video. The one in the middle counts.

| # | Do | Expect | If not |
|---|---|---|---|
| 1 | In the network: settings, System, "Turn on notifications", allow | "On for this device", and the first notification within 10 seconds | The server's log has the reason |
| 2 | Add a short video and close Winnow | A notification with title and suggestion | |
| 3 | Leave the network: Wi-Fi and VPN off, mobile data on. Have a video added from a computer | The notification comes within 10 seconds (SC-003) | Stop: this is the feature |
| 4 | The same after the phone has been lying still for an hour, screen off | The same. Note how long it took | The urgency does not reach Android ([R5](./research.md#r5-what-is-sent-and-how-it-goes-wrong)) |
| 5 | Close Chrome, still outside. Press the notification, with a clock. 20 times over the trial | The message within 5 seconds of the press (SC-004) | Shorten the 3 seconds, or stop |
| 6 | VPN on, and "Try again" at once | The gist | Note how long the VPN took. 15 seconds may be too short |
| 7 | Share five videos from the YouTube app | The one in the middle at most half a second longer than before (SC-007) | Is the rule for going past the script in use? ([R8](./research.md#r8-not-slowing-anything-down)) |
| 8 | Airplane mode, have a video added, a few minutes later the phone back on | The notification comes then | |
| 9 | In reach: open Winnow, go to another app for ten minutes, then press a notification | The gist, in the window that was open or in a new one. Note which. A phone freezes windows that nobody looks at, and a frozen one does not answer | Shorten the half second ([R7](./research.md#r7-pressing-a-notification)) |
| 10 | If there is an authority of one's own: a copy with its certificate, rows 1 to 3 | Note whether it works. The documentation will say so | |

## 2. Automated tests (no network, no push service)

```bash
scripts/build-ui.sh
```

```bash
scripts/run-tests.sh          # everything, all three engines; nothing may be skipped
```

```bash
npm test --prefix ui
```

```bash
scripts/lint.sh
```

```bash
scripts/container-smoke-test.sh
```

Every acceptance scenario has a test named after its story and number:

| Scenario | Where | How |
|---|---|---|
| US1 S1, S8, S9 | Core, Web | What a device reads after decrypting, for each row of the [table of texts](./data-model.md#notification) |
| US1 S2 | Chromium | The press with a window open, with unsaved words, and with one that does not answer. The new window in Vitest, and its address in a browser |
| US1 S3, S4, S7 | Core | The four places that tell, and every other end of a try that does not |
| US1 S5 | Web, Chromium | Three videos, three messages, three notifications |
| US1 S6 | Chromium, Vitest | The library and that gist in view, hidden, and a second device. In view without showing it: see below |
| US2 S1 to S7 | Three engines; where a notification comes, Chromium | Every row of the [section](./contracts/interface.md#the-section-in-the-settings), with an invented subscription |
| US3 S1 to S4 | The notification and the press in Chromium; the marked address and the message in three engines | A Winnow that refuses, one that stays silent, and a proxy's 404 and 502; then "Try again" |
| US3 S5 | Infrastructure | The `TTL`, and giving up after a day, with a clock that the test moves |
| US4 S1 to S3 | Web, three engines | Two devices; turning off the others; signing out |

These must be among them too, because a mistake would be hard to notice:

| Test | Requirement |
|---|---|
| The example of RFC 8291, and a message read again with the device's key | FR-019 |
| Addresses that are not on the list: another host, `http`, another port, a user name, a host that only ends alike, an IP address, a redirect | FR-021 |
| No device: no call at all, and the gist is not read | FR-020, SC-006 |
| Everything that leaves, searched for title, link, verdict, name and address of Winnow | SC-005 |
| The log of a success and of every failure, and all answers of the API, searched for endpoint, keys and title | FR-014a, FR-023 |
| Sent without an answer: not sent again. Never left: sent again | FR-004 |
| A push service that hangs: the gist is ready as fast as without it | FR-024 |
| In view without showing the result: the message page, a lost connection, another gist on a phone, the settings, the library when a gist was made again. The notification comes | FR-005 |
| Winnow cannot be asked: the section does not say "Off". Turning the others off fails: it says so | FR-010, FR-012 |
| Turned off from elsewhere, then opened there: it stays off | User Story 4 |
| A device without notifications keeps nothing. The test of 008 stays as it is | FR-018 |
| The script is not asked for the library, a gist, or `/add` | FR-018, SC-007 |
| A page that is open since before the update can turn them on | FR-011 |
| The same key after a restart, with the secret and without; another secret: the settings say off | FR-023 |
| A title with markup, a very long one, and one that is missing | FR-003 |
| A test that would call a real push service fails | FR-029 |
| The migration on SQLite and on PostgreSQL | |
| Accessibility check of the section in each state and of the message, light and dark, 320 px wide | FR-028 |

## 3. By hand, once before the release

| # | Do | Expect |
|---|---|---|
| 1 | The trial of part 1 once more, with the finished version | As there |
| 2 | 20 videos with Winnow closed | 19 notifications within 10 seconds (SC-001) |
| 3 | Chrome, Edge and Firefox on a computer: turn on, add a video, press | Each works. The open window comes to the front; without one, a new one opens |
| 4 | Firefox on Android | The same |
| 5 | The push services blocked in the firewall: turn on | "Could not reach the push service", and off |
| 6 | The same while it is on, then add a video | The gist as always. The log names the host and the reason, and nothing else |
| 7 | Sign out on a device, add a video | Nothing comes there |
| 8 | Turn on two devices, turn off the other from one | Only one is told, and the other says "Off" when it is opened |
| 9 | Quit the browser on a computer, add a video, start the browser an hour later | The notification comes then |
| 10 | With a screen reader: turn on, turn off, and the message page | It says what happened |
| 11 | If somebody has an iPhone: add to the Home Screen, turn on, press in and out of reach | Note it. Nothing depends on it |

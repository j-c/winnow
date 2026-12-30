# Quickstart & Validation: Add a Video Straight From YouTube

How to check that feature 008 works. Shapes and states are in the [contracts](./contracts) and the [data model](./data-model.md). Use invented addresses
and freely licensed videos for everything that others may see (FR-029).

## 1. The trial on the phone, before the rest is built

After step 2 of the [plan](./plan.md#order-of-work). It needs an Android phone with Chrome, and a copy of the branch with data of its own, at an HTTPS
address whose certificate the phone trusts: a second deployment, or a copy on the developer's machine behind a reverse proxy. The database does not
change, so the copy can start empty. For step 8 it is started once more with `forms`.

Rows 1, 2, 3, 5 and 7 can be tried before anything is built, with a throwaway page that is described like Winnow.

| # | Do | Expect | If not |
|---|---|---|---|
| 1 | Open Winnow in Chrome, menu, "Add to Home screen", "Install" | Winnow is among the apps, and not only a shortcut with Chrome's sign on it | Stop: User Story 1 needs another way ([R10](./research.md#r10-what-had-to-be-tried)) |
| 2 | YouTube app, a video, Share, find Winnow (perhaps behind "More") | It is there, with name and icon | The same |
| 3 | Choose it | Winnow opens, "Added", the video at the top | Winnow asks for a press: note it, and go on |
| 4 | Take the time from the press to "Added" | Under 3 seconds | Is the empty background script registered? ([R4](./research.md#r4-an-empty-background-script)) |
| 5 | Go back | YouTube again | Note where it leads |
| 6 | Share the same video again | Its gist opens | |
| 7 | Change the description of your taste in the installed app without saving, then share a video | The text is gone, without a question. The owner accepts this | |
| 8 | Switch on `forms`, sign out, share a video, sign in | That video is added | |
| 9 | Without a connection to Winnow, share a video | The browser says that Winnow cannot be reached | |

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
| Every row of "Who sent it" and "What happens", with `none`, `forms` and `oidc` | FR-020, FR-022, FR-023 |
| A real foreign page leads to `/add` by link, form, frame, script and new window, signed in and signed out, in three engines: nothing is added, also not after the sign-in | FR-023, SC-005 |
| Own, then a sign-in with `forms`, and with a provider that asks and one that does not: added once | FR-022, SC-004 |
| Noted video: another video, after 15 minutes, used twice | FR-022, FR-023 |
| No `Sec-Fetch-Site` at all: asked | FR-023 |
| A foreign request for a known and for an unknown video gets the same answer | FR-024 |
| Shared texts: link alone, with a title before and words behind it, in the title field, in brackets, at the end of a sentence, two links, a channel, nothing, 20 KB | FR-008 |
| After adding: reload, back, forward, page restored, gist deleted and then reloaded: one item, or none | FR-005 |
| Text with markup in `ask` and `novideo` is shown as text | |
| The description for installing has no errors in Chromium's own check | FR-006 |
| The background script answers no request and keeps nothing | FR-010, FR-011 |
| One list of links gives the same answer in C#, in JavaScript and in the pattern of the right-click menu | FR-001, FR-013 |
| The button in Chromium against a real Winnow: every state of the small window, from the menu and from the press | FR-004, FR-015 |
| The button on a page that is no video: no request to Winnow at all | FR-002, FR-014 |
| The manifest in the repository asks for exactly three permissions and for no host | FR-016, SC-007 |
| Set-up: every row of its table; the old host's permission is given back; the address is kept when a copy from another folder is loaded | FR-017, FR-018 |
| The download has every file of `ui/extension/` at the top and the address it was downloaded from, and needs a session | FR-017 to FR-019 |
| Accessibility check of the library's messages, the settings, the small window and the set-up page, in light and dark | FR-027 |

## 3. By hand, once before the release

| # | Do | Expect |
|---|---|---|
| 1 | From the settings page, install the button in Edge and in Chrome, with a clock | Under 5 minutes each. While installing, no access to any website is named |
| 2 | Press the button, then "Use this address" | The address of this Winnow is there already. The browser asks for that one host only |
| 3 | YouTube's start page, search, and the list beside a video: right-click picture and title, "Add to Winnow" | Added each time; the small window opens by itself; the page stays where it was |
| 4 | Open a video, press the button | Added; the video plays on |
| 5 | Right-click an advertisement in a list | No entry |
| 6 | Sign out of Winnow, add a video, press "Sign in" | That video is added after the sign-in |
| 7 | Block third-party cookies in the browser, add a video | Added, or by way of "Sign in" without entering anything |
| 8 | Unpack the download again into another folder and load it | One button, and the address is still there |
| 9 | The trial of part 1 once more, with the finished version | As there |
| 10 | 20 tries over both ways, with a clock | 19 of them say "Added" within 3 seconds (SC-003) |
| 11 | With a screen reader: add a video from the menu | It says what happened |

# Research: Add a Video Straight From YouTube

What was found out from 2026-12-29 to 2026-12-30, and what follows from it. "Tried" means here, in Chromium 159, Firefox 159 and WebKit 27.2 with
throwaway code. "Read" means in the documentation or in Chrome's source (version 162, so partly newer than the browsers in use). What only a real phone
or a real Edge can show is listed in [R10](#r10-what-had-to-be-tried).

## Short answers

| Question | Answer |
|---|---|
| Browser button for Edge and Chrome? | Yes, one for both. Tried against a real Winnow |
| Android's share menu? | Yes, by installing Winnow as a web app. Needs HTTPS. To be confirmed on a real phone first |
| In this repository? | Yes, both. The phone's part can only come from Winnow itself, and the button speaks to nothing but Winnow |
| What if sign-in is on? | Both use the browser's session. No tokens and no change to the sign-in, but a rule against foreign websites ([R2](#r2-who-sent-it)) |

## R1: One address for adding

**Decision**: Winnow gets the address `/add`. It takes a link or a shared text, as a form (`POST`, the phone) or in the address (`GET`, the browser
button when a sign-in is needed). The server decides, adds, and leads on to a page that adds nothing when it is loaded again.

**Why**: The rule about who sent it can only be kept by the server, because only the server sees the header it depends on. After the redirect, the
address in the browser's history is that of a gist or of the library, so reloading, going back and restoring a closed page add nothing (FR-005).

**Not chosen**

- *A page of the interface that adds through the API*: it cannot know who opened it, and would have to be told by the server anyway.
- *Only the API*: a phone can only open an address.

## R2: Who sent it

Today no website can make Winnow add a video: the API takes only JSON, which a browser does not send elsewhere without asking first. An address that adds
by being opened would change that, also with `Auth:Mode=none`.

**Tried**: what the browser says in `Sec-Fetch-Site`. The same in all three engines:

| How `/add` is reached | Value |
|---|---|
| Typed in, or opened by the browser button | `none` |
| A link on a foreign website | `cross-site` |
| A form on a foreign website | `cross-site`, and without the session cookie |
| Own, then the form of `forms` | `same-origin` |
| **Foreign**, then the form of `forms` | **`same-origin`** |
| **Own**, then a provider that asks for something | **`cross-site`** |
| Own, then a provider that knows the owner already | `none` |
| Any of them over plain HTTP, except on the same machine | not sent |

So after a sign-in the value is wrong in both directions. A cookie that was set at the first request was still there after every one of these ways.

**Read**, in Chrome's source for Android:

- A share that is sent **in the address** is opened from an unknown origin on purpose (`CustomTabActivityNavigationController.java`: "The sender of an
  intent can't be trusted, so we navigate from an opaque Origin"). It would look like a foreign website.
- A share that is sent **as a form** is opened from the app's own origin (`webapk_post_share_target_navigator.cc`). It says `same-origin`. In older
  versions, which name no origin, it should say `none`.
- A link that another app opens is treated like the first of these, so Winnow asks.

**Decision**

- The phone sends a form.
- **Own** is: a form with `same-origin` or `none`; an address with `none`; and whatever has the note of the next line. Everything else is foreign,
  also when nothing is said.
- When something own arrives and a sign-in is needed, Winnow notes the video in a cookie for 15 minutes, which only Winnow itself can set. After the sign-in that
  video, and only that one, is own.
- Something foreign is never added. Winnow shows the link in its field, and the owner presses "Get gist". No new page is needed for it.

**Why a form with `same-origin` is safe**: a foreign website cannot cause one. It can only lead to the sign-in, and browsers come back from there with
`GET`.

**Not chosen**

- *A signed mark in the address instead of the cookie*: somebody who reaches Winnow could fetch one for a video of their choice, claiming to be a
  browser, and lead the owner there.
- *A secret in the address that the phone shares to*: would work with an address as well, but the secret has to be made, kept and changed, and goes to
  Google when Winnow is installed.
- *Always asking on the phone*: one more press each time. It is what happens if the phone turns out to say something else, so nothing breaks.
- *Looking at the page that the owner came from*: websites can leave that out.

**Consequence for the spec**: over plain HTTP nothing is said about the origin. There, after a sign-in, one press is needed (FR-022 is changed). The
phone needs HTTPS anyway, and the browser button uses the API as long as there is a session.

## R3: Installing on a phone

**Read**: Chrome asks for HTTPS, a name, a start address, pictures of 192 and 512 px and a way of display
([install criteria](https://web.dev/articles/install-criteria)). A background script is not among them. **Tried**: Chromium has nothing to object to such a
description of Winnow, under Winnow's own security policy. Its one remark is that the kind of form should be named.
Without the link to that description in the page, the same Chromium on a computer no longer offers to install Winnow, and names `no-manifest` as the
reason; with it, it does. So a page can decide where it is an app. (Playwright's light Chromium never names a reason, so a test has to use the whole one.)

**A Winnow that only the owner's network can reach**: Google's server builds the app package. The browser sends it the description and the pictures
themselves (`webapk.proto`: `image_data`, "Actual bytes of the image"), so the request does not need Google to reach Winnow. What the server does
with it is not public.

**What Google learns** by it: Winnow's address, its name and icon, and that it can be shared to. Not what is shared.

**Decision**: a file `manifest.webmanifest` beside Winnow's icon, served to everyone like the other files, because it holds nothing of the owner. It is
asked for with cookies, so that a proxy with its own login lets it through.

## R4: An empty background script

**Read**: before Chrome sends a shared form, it looks for a background script (service worker) of the app. If the app has none at all, Chrome opens the
start page first and waits up to **5 seconds** for one (`kShareTargetWaitForServiceWorker`, on by default). It does not wait when there is one that
handles no requests.

**Decision**: Winnow registers an empty one. It handles nothing and keeps nothing, so Winnow behaves as before (FR-010, FR-011). **Tried**: registers
in all three engines under Winnow's security policy, without a message.

**Not chosen**: one that keeps pages or shared videos (the owner decided against it).

## R5: The browser button and Winnow

**Tried**: Winnow with `Auth:Mode=forms`, and a throwaway extension (Manifest V3) that calls the API from its background script.

| | `GET /api/v1/session` | `POST /api/v1/items` |
|---|---|---|
| Permission for Winnow's address, signed out | 401 | 401 |
| The same, signed in | 200, with the token against forged requests | 202 added, or 200 already there |
| The same, without that token | | 400 |
| No permission for the address | fails | fails |
| Signed in, and the browser blocks cookies of other sites (two ways to set it) | 200 | |
| A login of another program in front | recognised by its redirect, if the script does not follow it | |

**Decision**: the API as it is. The button reads the session each time, and keeps neither the token nor anything else but the address. When a sign-in is
needed it opens `/add?url=…` in a tab.

Chrome's documentation says that requests of an extension to a host with permission count as same-site, except where third-party cookies are blocked
([storage and cookies](https://developer.chrome.com/docs/extensions/develop/concepts/storage-and-cookies)). The exception did not show in the trial. If
it does, the button takes the owner for signed out and opens `/add`, which adds the video.

**No access to YouTube**: the browser gives the link of a right-click without any permission, and the address of the open page when the button is
pressed ([activeTab](https://developer.chrome.com/docs/extensions/develop/concepts/activeTab)). **Tried** on YouTube's search results and a channel's
list: the picture is inside an ordinary link to the video, also while its preview plays under the pointer. In the search results, where it was looked
at, YouTube leaves the browser's menu alone.

**The address of a page that is not a video is not sent to Winnow.** The button looks at it itself first. So the rule for what a video link is stands in
two places, C# and JavaScript, and both are tested with one list of examples.

## R6: Showing what became of it

**Decision**: the small window of the button (its popup). A press on the button opens it. After "Add to Winnow" in the right-click menu the button opens
it itself.

**Tried**: `action.openPopup()` from the background script opens it, it says what happened, and the page behind it stays as it is. Chrome has it for
everyone since version 127. If it cannot be opened, the button's icon gets a sign, and the next press shows the message.

**Not chosen**

- *Messages of the operating system*: switched off or collected on many computers, so a failure could go unseen.
- *A message in YouTube's page*: changes YouTube's pages (FR-016).
- *Only a sign on the icon*: is not in sight when the button is not pinned to the toolbar, and says nothing to a screen reader.

## R7: Getting it and updating it

**Decision**

- Its source is in `ui/extension/`, in plain JavaScript without a build step. What is in the repository is what runs in the browser. Types, formatting
  and unit tests come from the tools of `ui/`.
- It is part of the app like the prompts are (embedded), and `GET /add-to-winnow.zip` packs it. So the download always fits the Winnow it comes from,
  and there is nothing to publish or to build.
- Its manifest has a fixed public `key`. **Tried**: the browser then takes a copy from another folder for the same extension, and the address
  is still there. Without it, unpacking an update into a new folder would lose the address (FR-018). The private half was never kept. A store would
  want the line removed.

**Read**: files to install directly work only from the store on Windows and macOS
([distribution](https://developer.chrome.com/docs/extensions/how-to/distribute)). So the owner unpacks and loads the folder.

**Not chosen**: a download on GitHub (a second place with a version of its own); TypeScript with a build (a build for about 300 lines).

## R8: Setting it up

**Decision**: a page of its own in a tab, not the small window, because that closes as soon as the browser asks for permission. The owner enters the
address, the browser asks, and the page says whether Winnow answers and whether there is a session.

**Tried**: the permission can be asked for one address at run time (`optional_host_permissions`), so installing the button asks for none. A permission
holds for a host with all its ports.

## R9: Tests

- **`/add`**: every row of the table in the [contract](./contracts/adding.md#who-sent-it) as a test of the server, in all three modes, and the rows of
  R2 in three engines with a real foreign page and the fake provider.
- **The button**: Playwright can load it in Chromium (`Channel = "chromium"`, a profile of its own). Tried: the background script, the
  menu entry (`contextMenus.onClicked.dispatch`), the small window (through the browser's debugging port, because Playwright does not see it) and the
  set-up page. Tests load a copy whose manifest already has the permission for the test's address, because nobody can press the browser's
  question. Then `permissions.request` answers at once.
- **By hand**: that question itself, the right to see the open page after a real press, real Edge, and the phone.
- YouTube is a page that the test makes itself. No test needs the internet.

## R10: What had to be tried

**Answered on the owner's phone on 2026-12-30** ([validation](./checklists/validation.md)): Chrome installs a page like Winnow and puts it into the share
menu, a share says `same-origin` and brings the session cookie, the YouTube app puts the name into `title` and the link into `text`, and going back
leads to the video. Edge on Android installs it, but not into the share menu. With `forms`, a video that is shared while signed out is added after the
sign-in. Text in the open app that was not saved is gone after a share, without a question. The owner does not mind, so nothing is built against it.

| What | When it is tried | If it is not as expected |
|---|---|---|
| Android installs a Winnow that only the owner's network can reach, and shows it in the share menu | After step 2, on the owner's phone | User Story 1 needs a real app or another program. The rest stays |
| What the phone's browser says in `Sec-Fetch-Site` | The same trial | Winnow asks for one press |
| What the YouTube app shares, and in which field | The same trial | The link is looked for in all fields |
| Where "back" leads after sharing, and what happens to unsaved text in the open app | The same trial | The spec's edge case is decided anew with the owner |
| Edge opens the small window by itself | By hand after step 5 | The sign on the icon (R6) |
| YouTube's start page and the list beside a video | By hand after step 5 | They could not be loaded here without an account. The button in the toolbar works in any case |

## When tokens for the API are needed

With the first program that has no browser session: a command line, a bot, or a shortcut on an iPhone. The constitution asks for revocable tokens there
(Principle VI). That is a feature of its own.

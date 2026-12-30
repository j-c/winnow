# Contract: The Browser Button

An extension for Edge and Chrome on a computer (Manifest V3, version 127 or newer), called **"Add to Winnow"**. What each state means is in the
[data model](../data-model.md#what-became-of-a-try).

## What it asks the browser for

| | For what | Does the browser warn? |
|---|---|---|
| `activeTab` | The address of the open page, once the button is pressed | No |
| `contextMenus` | The entry in the right-click menu | No |
| `storage` | The address of Winnow | No |
| One host, asked for at run time | Calling the owner's Winnow | Yes, it names that host |

Nothing else: no access to YouTube or to other sites, no scripts in pages, nothing that a page can see or call.

## What it does

| | |
|---|---|
| Right-click on a link to a YouTube video, on any page | "Add to Winnow". Adds that video, then opens the small window |
| Right-click on anything else | No entry |
| Press on the button | Opens the small window and adds the video of the open page |
| The small window cannot be opened by itself, or is closed before Winnow has answered | A sign on the icon: "✓", or "!" when the video was not added. The next press shows the message instead of adding |

Links to a video are those of 001 (`watch`, `shorts`, `live`, `embed`, `v`, `youtu.be`, on the hosts of `YouTubeVideoId`).

## What it sends

Only to the address that was entered, and only the link of the video:

1. `GET /api/v1/session`, with the browser's cookies, without following a redirect
2. `POST /api/v1/items` with `{"url": …}`, and the token of the first answer if there is one

It takes something for Winnow when the first answer has `signedIn`, or is a problem whose type begins with `urn:winnow:problem:`. It gives up after
10 seconds.

## The small window

| State | Says | Offers |
|---|---|---|
| adding | "Adding…" | |
| `added` | "Added to Winnow." | "Open" |
| `there` | "Already in Winnow." | "Open" |
| `no-video` | "There is no YouTube video here." | |
| `not-set-up` | Opens the set-up page instead | |
| `sign-in` | "Not added yet. Sign in to Winnow, and it will be." | "Sign in" |
| `something-else` | "Not added. Something other than Winnow answered at {address}, perhaps a sign-in in front of it." | "Open Winnow" |
| `unreachable` | "Not added. Winnow cannot be reached at {address}." | "Try again", "Change the address" |
| `failed` | "Not added. Winnow answered with an error ({status})." | "Try again" |

- The words are a status for screen readers. The first button has the focus. Escape closes it, and so does a press anywhere else.
- "Open", "Sign in" and "Open Winnow" use a new tab.
- Colours, light and dark are Winnow's.

## The set-up page

A field for the address, "Use this address", and what came of it. The field has the address that is kept. Without one, it has the address in `home.json`,
which is only a suggestion: nothing is asked there before the press.

| | Says |
|---|---|
| Winnow answers, with a session or without protection | "Winnow answers. You can add videos now." |
| Winnow answers, no session | "Winnow answers. You are not signed in there yet.", with a link |
| Something else answers | "Something answers there, but it is not Winnow. If a sign-in stands in front of it, sign in there first." It is kept |
| Nothing answers | "Nothing answers at {address}." It is not kept |
| The browser's question was declined | "Without the permission of the browser the button cannot reach Winnow." It is not kept |

## Files

`ui/extension/`: `manifest.json`, `background.js`, `winnow.js` (addresses, links and calls, without anything of the browser's extension functions),
`popup.html`, `popup.js`, `setup.html`, `setup.js`, `style.css`, `home.json`, `icon-16.png` to `icon-128.png`. In the download they lie at the top, without
a folder.

`home.json` is `{ "address": null }` in the repository. The download has the address of its Winnow there. That is the page that led to the download
(`Referer`) if the browser says that it was one of Winnow's own (`Sec-Fetch-Site: same-origin`), so it is also right behind a proxy that Winnow was not
told about. Otherwise it is the address of the request. A foreign website that leads to the download cannot get its own address into it.

`version` in the manifest goes up by hand whenever one of these files changes.

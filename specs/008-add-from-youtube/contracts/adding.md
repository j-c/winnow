# Contract: The Address for Adding, and Installing

Adds to the addresses in the [contract of spec 004](../../004-interface-rearchitecture/contracts/ui.md). The HTTP API stays as it is
([`openapi.yaml`](../../001-youtube-gist/contracts/openapi.yaml)); `/add` is not part of it, because it is for browsers and answers only with redirects.

## New addresses

| Address | Gives | Session |
|---|---|---|
| `GET /add?title=&text=&url=` | A redirect, see below | Works without one, but then only leads to the sign-in |
| `POST /add`, form with the same fields | The same | The same |
| `GET /add-to-winnow.zip` | The browser button of this version | Needed |
| `GET /manifest.webmanifest`, `/sw.js`, `/icon-192.png`, `/icon-512.png`, `/icon-maskable-512.png` | Files for installing | Not needed, like all files |

All three fields may be missing, and something that is no form has none of them. At most 16 KB, otherwise 413.

## Who sent it

| Method | `Sec-Fetch-Site` | Noted video | It is |
|---|---|---|---|
| `POST` | `same-origin`, `none` | any | own |
| `GET` | `none` | any | own |
| any | any other, more than one, or none sent | names this video | own |
| any | any other, more than one, or none sent | none, or another one | foreign |

A request that the browser makes ahead of time (`Sec-Purpose`) is never own.

## What happens

| Video found | Own | Session | Winnow | Leads to (303) |
|---|---|---|---|---|
| yes | yes | yes, or `none` | adds it | `/?added={id}`, or `/items/{id}` when it was there |
| yes | yes | no | notes the video | `/login?returnUrl=/add?url={link}` |
| yes | no | any | nothing | `/?ask={link}`; without a session by way of the sign-in |
| no | any | any | nothing | `/?novideo={text}`; without a session by way of the sign-in |

- What a foreign request gets does not depend on whether the video is in the library, or on whether it was already added (FR-024).
- Nothing is kept from an answer (`no-store`).

## In the library

The page reads these words from its address, takes them out of it at once, and never adds anything because of them.

| Address | Shown at the link field |
|---|---|
| `/?added={id}` | "Added. Its gist is being made." The video is at the top of the list. The message goes with the next press on anything |
| `/?ask={link}` | The link in the field, and "Winnow does not know who sent this link. Press “Get gist” to add it." |
| `/?novideo={text}` | The text in the field, and "There is no YouTube video in this." |

- Where the field is in the bar, the first two begin at the middle of the window, so that they do not cover the list with the new video.
- The first two are polite messages for a screen reader, the third is announced at once. The focus goes to none of the buttons.
- With an empty text: "Nothing arrived. Share the video again." That happens when a login of another program stands in front of Winnow.

## Installing

`manifest.webmanifest`: name "Winnow", start and scope `/`, displayed as an app of its own, the pictures above, and

```json
"share_target": {
  "action": "/add",
  "method": "POST",
  "enctype": "application/x-www-form-urlencoded",
  "params": { "title": "title", "text": "text", "url": "url" }
}
```

- The page asks for it with `crossorigin="use-credentials"`.
- `/sw.js` is empty but for a comment that says why ([R4](../research.md#r4-an-empty-background-script)). It is registered after the page has loaded.
  Where that is not possible, nothing is said.
- The pictures are Winnow's icon. The maskable one fills the square, with the W inside the middle 80%.

## In the settings

After "Your taste", a part **"Adding videos"**:

- **"On a computer"**: what the button for the browser does; "Download the button"; the steps for Edge and for Chrome (unpack it to a folder that stays, open
  the extensions page, switch on the developer mode, load the folder, enter the address); the address of this Winnow, with "Copy"; and how to update
  (unpack it over the same folder and reload it, the address is kept). Without a secure address the browser lets no page copy, so "Copy" is missing
  there. If the browser refuses it, the address is marked instead, and the page says so.
- **"On an Android phone"**: what installing does and why (FR-019): "Installing puts Winnow among your phone's apps, with its own icon and window. It then
  also appears in the share menu, so you can send a video to Winnow straight from the YouTube app. It is the same Winnow with the same library: nothing
  is copied to the phone, and you can uninstall it like any other app." Then, on such a phone, "Install Winnow". Then the steps in Chrome, also without
  that button (menu, "Add to Home screen", "Install"), and that Winnow then stands in the share menu. That it has to be Chrome: Edge installs Winnow as
  well, but not into the share menu. That it does not work on an iPhone or iPad. If the page was not opened over a secure address: that this is what is
  missing.
- **"Install Winnow"** (FR-030): the page takes the browser's `beforeinstallprompt` as soon as it loads, on every page of Winnow, stops it with
  `preventDefault()`, and keeps it for the button, which calls `prompt()`. It works once, so the button goes away with the answer, and words take its place
  and the focus: "Your browser installs Winnow now." or "Winnow was not installed." When the browser sends another, the button is back. Without one
  (installed already, another browser, no secure address) there is no button.
- **Everywhere but on Android** the page takes the link to `manifest.webmanifest` out of itself before it has loaded. So Edge and Chrome on a computer do not
  take Winnow for an app, and have no sign for installing it in the address bar. Their menu can still make an app of any page.

# Data Model: Add a Video Straight From YouTube

**Feature**: [spec.md](./spec.md) | **Research**: [research.md](./research.md)

Winnow's database gets nothing new, there is no migration, and the HTTP API does not change. An added video is an item like any other
([data model of 001](../001-youtube-gist/data-model.md)).

## Shared text

What arrives at `/add`. Used once and not stored.

| Field | From the phone | From the browser button |
|---|---|---|
| `title` | Sometimes the title of the video, sometimes the link | – |
| `text` | Usually the link, with or without words around it | – |
| `url` | Empty on Android | The link |

**The video in it** is found in the order `url`, `text`, `title`. Each is cut at white space; the first piece that is a video link by the rule of 001
(`YouTubeVideoId`) counts. Before that, punctuation and brackets around a piece are taken off, because a link may end a sentence. What is passed on
is the plain link of that video, without anything for tracking.

Limits: the whole request 16 KB. Of a text without a video, the first 500 characters are shown: of the first field that is not empty, in the same order,
with its lines made one.

## Noted video

A cookie, only while a sign-in is going on ([R2](./research.md#r2-who-sent-it)).

| | |
|---|---|
| Name and value | `__Host-winnow.add` when the public address is HTTPS, otherwise `winnow.add`. The 11 characters of the video |
| Set | When something own arrives at `/add` and there is no session |
| Used | At the next request to `/add` with a session: if it names the same video, that request is own. It is then deleted, whether it did or not |
| Rules | Not readable by scripts, `SameSite=Lax`, `Secure` when the public address is HTTPS, 15 minutes. A request that the browser makes ahead of time neither uses nor deletes it |

With `__Host-` in its name, browsers take it only from Winnow's own address. Without that, another program on a neighbouring address of the same domain
could set it and so have a video added. Over plain HTTP nothing like it exists, but there nothing is own in the first place, except on the same machine.

There is one. If two videos are shared while signed out, the second one is noted, and Winnow asks about the first.

## Address of Winnow

Kept by the browser button in that browser (`storage.local`, which the browser does not copy to the owner's account). Until one is kept, the button suggests
the address that it was downloaded from.

| Entered | Kept |
|---|---|
| `winnow.example.com`, `winnow.example.com/items/…` | `https://winnow.example.com` |
| `http://winnow.example.com:8080/` | `http://winnow.example.com:8080` |
| Anything that is no address, or neither `http` nor `https` | Not taken: "That is not an address." |

A new address takes the place of the old one only when the browser has given permission and something answers there. Then the permission for the old host
is given back, unless it is the same host.

## What became of a try

What the button knows after each try, until its small window has shown it. It is only in the browser's memory (`storage.session`), because the browser
stops the background script when it has nothing to do. Several can wait: the newest is shown, older ones that went well are forgotten then, and an
older one that did not is told at the next press, not in the same window: there it would look like the answer to the last press.

| State | When | Leads to |
|---|---|---|
| `added` | 202 | The gist's page |
| `there` | 200 | The gist's page |
| `no-video` | The page or link is no video link; nothing was sent. Also when Winnow says so | – |
| `not-set-up` | No address, or no permission for it any more | The set-up page |
| `sign-in` | 401 with a problem of Winnow | `/add?url=…` in a tab |
| `something-else` | A redirect, or an answer that is not Winnow's | `/add?url=…` in a tab |
| `unreachable` | No answer within 10 seconds | "Try again", the set-up page |
| `failed` | Any other answer of Winnow | "Try again" |

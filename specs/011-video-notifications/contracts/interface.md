# Contract: Notifications on the Device

## The section in the settings

Group **System**, section "Notifications", before "Export". It is a **preference of a device**
([how the settings grow](../../010-settings-redesign/contracts/settings.md)) that Winnow has to know too, because it does the sending.

It always says: "Winnow can tell this device when a gist is ready, also while Winnow is closed. The notification shows the video's title and the
suggestion. It goes through a service of the browser's maker, which cannot read it."

How it is on this device (FR-009, FR-010). The first row that holds counts:

| How it is | Shown |
|---|---|
| Not a secure address | "This needs an address with https." |
| iPhone or iPad, and not opened from the Home Screen | "On an iPhone or iPad, first add Winnow to the Home Screen: Share, then “Add to Home Screen”. Then open it from there." |
| The browser lacks something for it | "This browser cannot do it." |
| The browser blocks them | "The browser blocks notifications from Winnow. Allow them in its settings for this site, then come back." |
| Winnow cannot be asked | "Winnow could not be asked about notifications.", the reason, and "Try again" |
| The browser is subscribed with Winnow's present key, and the server knows it | "On for this device." and "Turn off" |
| Anything else | "Off for this device." and "Turn on notifications" |

Until the answer is there, it says neither "On" nor "Off".

| After "Turn on notifications" | Shown |
|---|---|
| All is well | "On for this device.", and the first notification |
| The browser's question was closed without an answer | "Off for this device.", as before |
| `push_unreachable` | "Winnow could not reach the push service of this browser. Notifications are off." and "Try again" |
| `push_refused` | "The push service of this browser refused the first notification ({number}). Notifications are off." and "Try again" |
| `unknown_push_service` | "Winnow does not know the push service of this browser, so notifications are not possible here." |
| The browser could not subscribe, or Winnow could not be asked | "Notifications were not turned on.", the reason, and "Try again" |

With others (FR-012): "Also on for 2 other devices." and "Turn off on all other devices", which asks once: "They get no more notifications until you
turn them on there again."

| When turning off goes wrong | Shown |
|---|---|
| This device, and Winnow cannot be told | "Off for this device." The subscription in the browser has ended, and the push service reports the device as gone |
| This device, and the browser does not end the subscription either | "Notifications were not turned off.", the reason, and "Try again" |
| The other devices | "The other devices were not turned off.", the reason, and "Try again". The number stays |

- The state is read again when the page comes back into view, because one goes away to change the browser's settings.
- What changes is said to screen readers. Nothing outside of this section mentions notifications (FR-008).

## When a message arrives

| | |
|---|---|
| Shown | `title` and `text`. No picture, no buttons |
| The same video again | Takes the place of the older one and sounds again (`tag` is the item, `renotify`) |
| A visible window of Winnow says that it shows this result | Nothing is shown, except with Apple's push service |
| No window is visible, none says so within half a second, or the browser cannot tell | It is shown |
| A message that cannot be read | "Winnow", and "Something is ready." A browser may take the permission away when nothing is shown |

A window says so only if, within the last minute, this video changed on its screen from being made to ready or given up: in the library's list, or on the
video's own page. So a page that has lost its connection does not say so. On a wide screen the list stands beside an open gist and counts. A gist that is
made again changes only on its page, and not in the list. The message page below never says so.

## When it is pressed

FR-006:

1. The notification goes, and what it said is kept under the address of its item.
2. The window of Winnow that was used last is asked. It answers at once, gets the focus, asks about words that are not saved, and if it may leave, loads
   `/items/{id}?notified`.
3. Without a window, or without an answer within half a second, a new one opens that address.
4. The first notification opens `/settings/system` in the same way, without the mark.

## The marked address

`/items/{id}?notified`. The server answers it like `/items/{id}`. Only the background script sees a difference, and it handles no other address:

| Winnow | Then |
|---|---|
| Answers within 3 seconds, also with a redirect to a sign-in | That answer |
| Does not, or the answer is 404, 502, 503 or 504. Winnow never answers a gist's address with one of these | The message below |

With `?notified=again` it is 15 seconds. The page takes the mark out of its address at the start and removes what was kept about the item. So loading it
again, a bookmark and the way back from the sign-in have the plain address.

Every other request goes past the script (`addRoutes`), or is not answered by it where a browser lacks that.

## The message

A page of its own, `/unreached.html`, kept on the device while notifications are on. In Winnow's colours, light and dark.

> **Winnow cannot be reached**
>
> *{title}*
> {text}
>
> If your Winnow is in a private network, connect to that network or its VPN. Then try again.
>
> [Try again] [Open the video on YouTube]

- "Try again" loads `/items/{id}?notified=again`. Meanwhile it says "Trying…". If that fails, the page is there again and says "Still out of reach."
- Nothing is tried without a press.
- The link is `https://www.youtube.com/watch?v={video}`. If what was kept is missing, the page comes without title, text and link.
- Title and text are put in as text, never as markup.
- It answers the background script like a window of Winnow does, so that a second notification uses the same window.

## Signing out

First the page asks about words that are not saved. If the owner stays, notifications stay on. Otherwise, before it signs out, it turns them off for this
device, waiting at most 3 seconds for the server. It ends the subscription in the browser and removes everything of
[this list](../data-model.md#on-the-device). Then it signs out as before. A session that ends by its age changes nothing (FR-013).

# Data Model: Be Told When a Gist Is Ready

**Feature**: [spec.md](./spec.md) | **Research**: [research.md](./research.md)

One new table, with a migration for SQLite and one for PostgreSQL. Items, gists and suggestions do not change.

## Notified device

One browser for which the owner turned notifications on (table `NotifiedDevices`).

| Field | Type | Rules |
|---|---|---|
| `Id` | string(43) | PK. SHA-256 of `Endpoint`, as base64url. The device computes it as well, and the server checks it |
| `Endpoint` | string(2048) | The address at the push service. Passes the [list of hosts](./contracts/push-services.md#which-addresses). **Secret** |
| `P256dh` | bytes(65) | The device's public key: an uncompressed point on the curve P-256. **Secret** |
| `Auth` | bytes(16) | The device's shared secret. **Secret** |
| `Since` | timestamp | When it was turned on. Stays when the address is renewed |

- Secret means: in no log, page, answer of the API or export (FR-023). It is not encrypted in the database: whoever can read that has the gists already,
  and cannot send anything without Winnow's key, which is not in it.
- There is no name, no browser and no link to a session or an item.
- It is not the owner's collection, so the export does not have it. Nothing else that is stored changes, and all of it stays exportable (Principle VI).

**From off to on and back**

| From | By | To |
|---|---|---|
| Off | Turned on, and the push service took the first notification | On |
| On | The browser changed its address, and the page sent the new one with the old `Id` | On, as a new row with the old `Since` |
| On | Turned off here; signed out; turned off from another device; 404 or 410 from the push service | Off, and the row is deleted |

## Winnow's key for push services

A private key on P-256. Not in the database ([research R2](./research.md#r2-winnows-key-for-push-services)).

| `DataProtection:Key` | The key |
|---|---|
| Set | Computed from it: HKDF-SHA-256 with the words `winnow push key`, 48 bytes, reduced to a valid private key. Never stored |
| Not set | Made at the first need, and kept in `{DataDirectory}/keys/notifications.key` as base64, readable only by its own user |

Its public half is given to every signed-in page. The start of the log says where the key comes from, as for the session key, and never the key.

## Notification

What is sent to a device. Never stored on the server.

| Field | Rules |
|---|---|
| `item` | The ID of the item. Missing in the first notification, which is about none |
| `video` | The 11 characters of the video, for the link to YouTube. Missing in the first notification |
| `title` | The title, or the link when it is not known. More than 200 characters are cut, with "…" at the end and never inside a character |
| `text` | One line, from the table below |

By FR-003a, in the words that the library uses:

| What happened | `text` |
|---|---|
| Gist ready, with a suggestion | `Gist ready. Suggestion: Watch`, or `Skim`, or `Skip` |
| The same, and it was a close call | `Gist ready. Suggestion: Skip (close call)` |
| Gist ready, without a suggestion, or the owner has rated it | `Gist ready.` |
| Given up on a new video, or on one that was tried again | `There is no gist for this video.` |
| Given up on reprocessing | `The gist could not be made again.` The old one stays |
| First notification | `Notifications are on for this device.`, with the title `Winnow` |

Whether there is a suggestion, and whether the owner has rated the gist, is read when the message is made. If the item is not there any more, there is
none.

## On the device

| What | Where | From | Until |
|---|---|---|---|
| The `Id` under which the server knows this device | Cache `winnow-notifications` | Turned on | Turned off or signed out |
| The message page with its script and style sheets | The same cache | Turned on; read again at each start | The same |
| What a pressed notification said (`video`, `title`, `text`) | The same cache, under the address of its item | The press | That gist was opened, or the line above |

One cache holds all of it, so turning off removes one thing, and the rule that the interface writes nothing to `localStorage` stays
(`InterfaceSourceTests.cs`). A device on which notifications are off keeps none of it (FR-018).

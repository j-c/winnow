# Contract: What Winnow Sends to Push Services

By RFC 8030 (sending), RFC 8291 (encryption) and RFC 8292 (who sends).

## Which addresses

`https`, port 443, no user name, and one of these hosts. Checked when a device is turned on and before each message. Redirects are not followed.

- `fcm.googleapis.com`
- `updates.push.services.mozilla.com`
- `*.notify.windows.com`
- `web.push.apple.com`

These are also what a firewall has to let out. Nothing has to be let in (FR-015). A proxy for outgoing calls is used when the usual variables of the
environment name one.

## The call

`POST {endpoint}`

| Header | Value |
|---|---|
| `TTL` | What is left of the day since the gist was ready, in seconds (FR-007). For the first notification 60 |
| `Urgency` | `high` |
| `Content-Encoding`, `Content-Type` | `aes128gcm`, `application/octet-stream` |
| `Authorization` | `vapid t={statement}, k={public key}` |

- The statement is signed with ES256 and says: `aud`, the origin of the endpoint; `exp`, 12 hours from now; `sub`, `https://github.com/j-c/winnow`.
- The body is the [notification](../data-model.md#notification) as JSON, encrypted for this device, with a new key pair and a new salt each time.
- Nothing else is sent. No header names the version, the owner or the address of Winnow.

## When

- After an item was stored as ready or as given up, at the four places where that happens: a new video and a reprocessed one, ready and given up. A
  video that is tried again is a new one in this sense. A failure with another automatic try, a new suggestion, a rating and the check do not send
  anything (FR-001, FR-002).
- The worker that makes gists only leaves a note and goes on (FR-024).
- Without a device there is no call for a gist, and the gist is not even read for it (FR-020).
- Each device is served by itself. A slow one does not hold up another.
- Before each further try Winnow looks whether the device is still on.

## Answers

| Answer | What follows | Log |
|---|---|---|
| 2xx | Done | – |
| 404, 410 | The device is forgotten | Information: a device is gone |
| 429, 5xx, or the message never left | Again after 10 s, 20 s, 40 s and so on, at most 1 h, or after `Retry-After` if that is longer. Given up a day after the gist was ready | Warning at the first failure and when given up |
| Any other, or none after the message had begun to leave | Given up. It may have arrived, and there must not be two (FR-004) | Warning |

A connection may take 10 seconds, and the whole call 30. For the first notification it is 10, and there is no second try.

A line in the log has the time, the host of the push service, and the reason. It never has the rest of the address, the item, the title or a key
(FR-014a, FR-023).

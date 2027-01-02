# Contract: The API for Notifications

Joins [`openapi.yaml`](../../001-youtube-gist/contracts/openapi.yaml) when it is built (FR-027). As everywhere: a session where Winnow is protected,
otherwise 401, and for a change also the token against forged requests. A change is never a plain form, so another website cannot send one, also with
`Auth:Mode=none` (FR-022).

`{id}` is the `Id` of a [device](../data-model.md#notified-device), 43 characters of base64url.

## `GET /api/v1/notifications?device={id}`

How things are. `device` is missing when this browser has no subscription.

```json
{ "publicKey": "BP4z9KsN6nGR…", "isOn": true, "others": 2 }
```

| Field | |
|---|---|
| `publicKey` | Winnow's key for push services, 65 bytes as base64url |
| `isOn` | Whether the server knows `device` |
| `others` | How many other devices have them on |

## `PUT /api/v1/notifications/devices/{id}`

```json
{ "endpoint": "https://push.example.com/…", "p256dh": "BCVxsr7N…", "auth": "BTBZMqHH…", "replaces": null }
```

| `{id}` | `replaces` | What happens | Answer |
|---|---|---|---|
| Known | any | The keys are stored again. Nothing is sent | 204 |
| Unknown | none | The first notification is sent. If the push service takes it, the device is stored | 204, or 409 |
| Unknown | a known device | The device takes its place. Nothing is sent | 204 |
| Unknown | an unknown device | Nothing: it was turned off meanwhile | 404 `not_found` |

| Refused | Code |
|---|---|
| `{id}` is not the hash of `endpoint`, `endpoint` is longer than 2048 characters, or a key has the wrong length or is no point on the curve | 400 `invalid_request` |
| `endpoint` is at none of the [push services](./push-services.md#which-addresses) | 400 `unknown_push_service`, new |
| The push service could not be reached, or did not answer within 10 seconds | 409 `push_unreachable`, new |
| The push service refused the first notification | 409 `push_refused`, new; `detail` has the number of its answer |

No answer repeats what was sent in. 409 and not 502, because some proxies put a page of their own in the place of a 502.

## `DELETE /api/v1/notifications/devices/{id}`

Turns one off. 204, also when it was not known.

## `DELETE /api/v1/notifications/devices?except={id}`

Turns off all others. Without `except`, or when that one is not known, all. 204.

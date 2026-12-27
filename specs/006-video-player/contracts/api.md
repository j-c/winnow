# Contract: HTTP API

Changes `/api/v1` ([openapi.yaml](../../001-youtube-gist/contracts/openapi.yaml)) in one place.

## `Ready` (changed)

The first message of `GET /events` gets one field:

| Field | Type | Meaning |
|---|---|---|
| `watchedAfterSeconds` | integer, 0 to 3600 | The web interface marks a video as watched when it has played for more than this many seconds |

Required, so that a client can rely on it. Older clients ignore it.

## Used as it is

- Setting the watched mark, now also after playback. The answer and its effect stay the same, and so does taking it back.
- `videoUrl` of key points and additions, and `video.url` and `video.videoId`.

Winnow gets no message about playback: neither the moment nor how long (FR-030).

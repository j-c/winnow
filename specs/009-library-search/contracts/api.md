# Contract: HTTP API

Two new operations in the [contract of the API](../../001-youtube-gist/contracts/openapi.yaml), where they are entered with the first step that builds
them. Everything that is there stays as it is, also `GET /api/v1/items`. Sign-in as everywhere; with the session of a browser, the token against
forged requests is needed as for every POST. Neither operation changes anything.

They are POST so that what is searched for does not stand in an address ([R5](../research.md#r5-the-search-travels-in-the-body-of-a-request)).

## `POST /api/v1/items/search` (`searchItems`)

| Field | Type | Meaning |
|---|---|---|
| `words` | text, at most 1,000 characters | What was typed ([matching](./matching.md)). Missing, empty or only marks: no search by words |
| `verdicts` | list of `watch`, `skim`, `skip` | One of them is enough |
| `tags` | list of texts, at most 20, with at most 100 characters each | All of them are needed. Spaces and hyphens make no difference |
| `untagged` | yes or no | Only gists without tags. Not together with `tags` |
| `match` | `exact` (default) or `similar` | Which of the two lists |
| `item` | ID | Only this item: tells whether it fits |
| `cursor`, `limit` | as in `listItems` | |

All are optional. With none of them the answer has the whole library.

```json
{
  "items": [ { "id": "01K…", "status": "done", "video": { "title": "Sourdough at high altitude" } } ],
  "nextCursor": null,
  "found": { "exact": 1, "similar": 0 },
  "matches": {
    "01K…": { "in": "keyPoint", "text": "… thin air, dough rises faster, so the second rise …", "marks": [ { "start": 17, "length": 5 } ] }
  }
}
```

- `items` are the same as in `listItems`, newest first. `nextCursor` works in the same way and belongs to the same search.
- `found` has the number of all that fit, not only of this page. With `item` it is only about that one.
- `matches` has an entry for each item of this page that needs a line ([matching, 6](./matching.md#6-the-line-under-a-row)). `in` is `tag`, `summary`,
  `keyPoint`, `quote` or `watching`. `start` and `length` count UTF-16 units, as JavaScript and C# do.

## `POST /api/v1/tags/search` (`searchTags`)

The tags of the gists that a search finds, with how many of these have each. Fields: `words`, `verdicts`, `tags` and `untagged` as above, and

| Field | Type | Meaning |
|---|---|---|
| `match` | `exact` (default) or `all` | `all` counts the similar ones as well, for a list that shows them |
| `like` | text, at most 100 characters | Only tags that fit this, by the rules for exact words |
| `limit` | 1 to 100, default 50 | |

```json
{ "tags": [ { "name": "baking", "count": 14 }, { "name": "sourdough", "count": 6 } ], "total": 2, "untagged": 3 }
```

- The most frequent first, then by the alphabet. `total` is the number of tags without `limit`. `untagged` does not depend on `like`.
- Chosen tags are among them, with the number of all that were found.

## Errors

| When | Answer |
|---|---|
| A text or list that is too long, an unknown verdict, `match` or cursor, `tags` together with `untagged` | 400 `invalid_request`. It says which field, and never repeats what was sent |
| Not signed in; token missing | 401 `unauthenticated`; 400 `csrf_failed`, as everywhere |
| `item` does not exist, or is deleted | 200 with nothing found |

## Privacy

What is in these requests is not written to a log, stored, or given to a model. This also holds for errors.

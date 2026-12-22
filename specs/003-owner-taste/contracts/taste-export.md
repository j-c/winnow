# Contract: Taste Export

One UTF-8 JSON file, indented, named `winnow-taste-<date>.json` (FR-027). It can be read without Winnow. Importing it is out of scope.

```json
{
  "format": "winnow-taste",
  "version": 1,
  "exportedAt": "2027-01-05T09:30:00Z",
  "description": { "text": "…", "isDefault": false, "updatedAt": "…" },
  "ratings": [
    {
      "id": "…",
      "ratedAt": "…",
      "verdict": "skip",
      "reasons": ["gist_was_enough"],
      "words": null,
      "watched": true,
      "source": {
        "title": "…", "link": "https://www.youtube.com/watch?v=…", "maker": "…", "makerLink": "…",
        "contentKind": "video", "durationSeconds": 900, "gistDeleted": false
      },
      "gist": {
        "language": "en", "tldr": "…", "audience": "…",
        "keyPoints": [ { "startSeconds": 24, "text": "…", "quote": null } ],
        "additions": [ { "startSeconds": 0, "what": "…", "kind": "filler" } ],
        "missing": [ { "startSeconds": 0, "endSeconds": 0 } ]
      },
      "suggestions": [
        {
          "answeredByRating": true, "ofEarlierGist": false,
          "verdict": "skim", "reason": "…", "closeCall": false,
          "jumpTo": [ { "target": "addition", "ordinal": 2 } ],
          "provider": "…", "model": "…", "createdAt": "…",
          "tasteDescription": "…", "ratingsUsed": ["…"]
        }
      ],
      "captions": { "language": "en", "kind": "auto_generated", "segments": [ { "startSeconds": 0.0, "durationSeconds": 2.5, "text": "…" } ] }
    }
  ]
}
```

- Every rating is included, those of deleted gists too, with everything FR-008 keeps.
- `suggestions` has every suggestion made for the item, oldest first. `ratingsUsed` has the IDs of ratings; one that has been removed since is not in
  the file.
- `captions` are only there (not `null`) when the gist was deleted. For a gist in the library, they are part of the library and not of the taste.
- `tasteDescription` is `null` when that text was deleted by a reset, or when the suggestion is older than this feature.
- The file is written while it is read from the database, one rating at a time, because captions can make it large.

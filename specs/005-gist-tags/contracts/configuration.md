# Contract: Configuration

| Key | Required | Meaning |
|---|---|---|
| `Llm:Tasks:tags:*` | no | The tags of a gist, made from the finished gist and the tags that the library has. Same keys as the other tasks; falls back to `gist` |

No other setting. The number of tags, their language (English), the number of library tags that are sent, the limit of 30 seconds, and the numbers for
the layouts are fixed.

To be written into `docs/configuration.md` and `docs/deployment.md`:

- What the provider of the `tags` task gets: title, TL;DR and key points of the gist, and up to 300 tags of other gists. Together these tags show what
  the owner is interested in (FR-025). None of it is written to the log.
- After the update, new gists have tags. Older ones get them with "Reprocess" on the gist, which makes the whole gist again.
- "Reprocess" uses the model like a new submission, but does not contact YouTube.
- Tags are in English, also when `Winnow:GistLanguage` is another language.
- A model that needs more than 30 seconds for the tags of a gist gives none. The gist is there all the same.
- In "What is kept when you delete a gist": the tags are deleted, also when the rating is kept.

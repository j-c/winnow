# Contract: Configuration Changes

Additions to the [configuration of spec 001](../../001-youtube-gist/contracts/configuration.md). `docs/configuration.md` is updated with them.

| Key | Required | Notes |
|---|---|---|
| `Llm:Tasks:verdict:*` | no | Same keys as `gist`; falls back to `gist` (FR-022) |
| `Llm:Tasks:additions:*` | no | Same keys as `gist`; falls back to `gist`. Only used for gists made before this feature |
| `Llm:Tasks:gist:MaxOutputTokens` | no | **Default changes from `2000` to `4000`**, because a gist now also has what watching adds. A lower value set by the deployer has to be raised |
| `Winnow:RatingLimit` | no | Default `30`; 1 to 100. The most ratings a verdict is given (FR-019) |

There are no new secrets.

**What is sent to the model provider** (FR-029): for a verdict, the gist, the taste description, and of each rating used: verdict, reasons, up
to 100 characters of the owner's own words, "watched", the earlier suggestion, the maker, the length, the share of filler and the start of the
TL;DR. This goes to the provider of the `verdict` task and to nobody else. The documentation says so.

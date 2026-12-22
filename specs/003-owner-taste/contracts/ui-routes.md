# Contract: Web UI Changes

Additions to the [routes of spec 001](../../001-youtube-gist/contracts/ui-routes.md). Same rules: session, antiforgery, 360 px wide, touch targets
of at least 44×44 px. Every form also works without htmx: it posts and redirects back.

| Route | Method | Purpose | Spec |
|---|---|---|---|
| `/items/{id}/rating` | POST | Agree or set a verdict, add or remove a ready-made reason, the owner's words. Returns the rating part of the page | US1 |
| `/items/{id}/rating/remove` | POST | Remove the rating | FR-003 |
| `/items/{id}/watched` | POST | Set or remove the watched mark. Also called by the script when a link to the video is opened (research R15) | FR-005 |
| `/items/{id}/suggestion` | POST | Make the verdict again | US3 |
| `/items/{id}/delete` | GET, POST | For a rated gist: says what is kept, with a checkbox "Forget my rating as well" (off) | FR-008 |
| `/taste` | GET | Description, ratings (newest first, loaded as you scroll), export, resets, and the check | US4, US5 |
| `/taste/description` | POST | Save | FR-024 |
| `/taste/description/reset` | GET, POST | Confirm, then back to the default | FR-025 |
| `/taste/ratings?cursor=…` | GET (htmx) | Next page of ratings | FR-026 |
| `/taste/ratings/{ratingId}` | GET, POST | Correct or remove one rating, also when its gist was deleted | FR-026 |
| `/taste/ratings/clear` | GET, POST | Confirm, then remove all ratings | FR-026 |
| `/taste/export` | GET | Download | FR-027 |
| `/taste/check` | GET, POST | Before: number of gists, lists to write, model calls. During: progress. After: the result | US5 |
| `/taste/check/stop` | POST | Stop it | FR-033 |

The page header gets a link "Taste".

## The gist page, in order

1. TL;DR.
2. **Suggestion**: the verdict and its reason, "Close call" where it applies, "Best for …". After a rating, "You said: …" stands above the
   suggestion, which stays readable.
3. **Rating**, right after the reason: "Agree", and the other two verdicts as "Should be Watch", "Should be Skim" or "Should be Skip". After a
   rating: the four ready-made reasons as toggles, "I watched it" (already on when the video was opened from Winnow), a text field, and "Remove". Without a suggestion: all three verdicts and
   no "Agree".
4. **Key points**, with "worth jumping to" where the suggestion marks them.
5. **What watching adds**: each part with its time as a link, the text, and "filler" shown as a label and in a quieter colour, not by colour
   alone. Substance parts can have "worth jumping to". The list is open. Empty: "Watching adds nothing beyond this gist." Never made: the
   section is left out.
6. Notes on missing parts and captions, as today.
7. "What this suggestion was based on", folded: the ratings that were considered, whether the description has changed since, and the model.
   "Suggest again" stands beside it.

## States

- **Verdict being made again**: "Suggest again" loads the page again, because the event stream of a gist page is closed once its gist is finished.
  The previous suggestion stays, with "Making a new suggestion…", and the page is updated over its new stream, which stays open until the
  suggestion is there.
- **Verdict failed**: "Winnow could not make a suggestion", or "… a new suggestion" with the previous one still shown, and "Try again".
- **While a live update redraws the gist**, text typed into the reason field is kept, with the focus and the cursor.
- **Library row**: the owner's verdict as "You: …", otherwise the suggestion, with "Close call" where it applies. Order and number of rows do
  not depend on it.
- **Check running**: "Checking… 5 of 30" with a progress bar and "Stop", over the live stream `/events?view=check`; the last result stays below it.
- **Check with fewer than 10 rated gists**: the result, with "Too few ratings to conclude anything".
- **Check**: tokens and model are in a folded "Details".

## Fit with the interface redesign

The [design research](../../../docs/design/interface-redesign/README.md) keeps a slot for the rating and leaves its design to this spec. The page
order, the place of the rating and its wording follow the mockups. This feature is built on today's pages, without the player, the new layouts
or the new colours. Four points are for the spec of the redesign:

- **What watching adds** is not in the mockups yet. It needs a place in the gist column and in the phone's watch view.
- **Marked points**: a Skim can now also mark parts of what watching adds. "Play the N marked points" and the marker strip have to include them.
- **Watched**: the player sets the mark only after more than 3 seconds of playback, with the number of seconds as a setting (FR-005a).
- **The rating at the end of a video** uses the same component, so it can be shown a second time there.

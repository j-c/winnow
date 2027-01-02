# Contract: Web Interface

Replaces the page contracts of [spec 001](../../001-youtube-gist/contracts/ui-routes.md) and
[spec 003](../../003-owner-taste/contracts/ui-routes.md). What each part means still comes from those specs.

## Addresses

| Address | Shows | Layout |
|---|---|---|
| `/` | Library; from 768 px the full list and an invitation | All four |
| `/items/{id}` | A gist, or its status or failure | All four |
| `/items/{id}#t{seconds}` | The same, with the transcript at that line. The form is today's, so old links keep working | All four |
| `/settings` | Your taste: description, ratings, export, resets, way to the check. Until v0.3.1 this was `/taste`. Since [spec 008](../../008-add-from-youtube/contracts/adding.md) also "Adding videos". At the end, small and grey, the version: "Winnow v1.2.3", or "Winnow, build 1a2b3c4" for an image without one. *Changed by [spec 010](../../010-settings-redesign/contracts/ui.md): groups, each at `/settings/{group}`, and the ratings at `/taste/ratings`* | One column |
| `/taste/ratings/{ratingId}` | One rating | One column |
| `/taste/check` | The check | One column |
| anything else | "There is no such page", with a link to the library | One column |
| `/login`, `/signed-out`, `/access-denied`, `/auth-error` | Pages of the server, which work without a session | One column |
| `POST /logout`, `/signin-oidc` | As today | |
| `/add`, `/add-to-winnow.zip`, `/manifest.webmanifest`, `/sw.js` | Not pages: see [spec 008](../../008-add-from-youtube/contracts/adding.md) | |
| `/healthz`, `/openapi/v1.json`, `/api/…` | Not pages: the health check and the HTTP API, as today | |

The app's page needs a session like every other address. Without one the server redirects to the sign-in and back. Without JavaScript the page says
that Winnow needs it.

## Files and headers

| What | Rule |
|---|---|
| `/assets/*` (hash in the name) | May be kept for a year. A missing one is 404 |
| The app's page and all other files | `no-cache` |
| Every page | Content security policy: only Winnow itself, and pictures from `ytimg.com`; no framing by other sites ([research R14](../research.md#r14-nothing-from-elsewhere)) |

## Frame

| Part | Phone | Tablet | Laptop and desktop | 21:9 |
|---|---|---|---|---|
| Bar at the top | Way back or name, Settings as a gear, Sign out | Name, the link field in the middle, Settings, Sign out | As tablet | As tablet |
| Link field | Top of the library | In the bar | In the bar | In the bar |
| List | The library page | Strip of pictures, 72 px; opens as a dialog over the page | 320 px | 360 px |
| Gist | One column, at most reading width | Left of two equal columns | Middle | At most 760 px |
| Video's place | With the title | Top of the right column | Top of the right column | Third column |
| Transcript | Closed, at the end | Right column, open | Right column, open | Fourth column, open |

- Order in the document, and so for Tab and screen readers: link past the list, bar, list, gist, video's place, transcript.
- The link field is in the bar on the library and on gists, and not on the pages with one column.
- The link field is one field: the sign for a link, the link, and the button "Get gist" inside its edge.
- A row of the list has the title over its whole width, the channel and length, and in its last line the verdict and the button for deleting.
  The verdict is a pill alone. Only screen readers are told in words whose it is.
  *Since [spec 009](../../009-library-search/contracts/ui.md)* a row that was found by something it does not show has one more line that says what.
- **The owner's own verdict has a small sign after its word in the pill**, in the list and on the gist: a check mark where Winnow suggests the same
  now, or else a pencil, also where there is no suggestion. Winnow's own has none. A new suggestion can change the sign. Screen readers hear "You:
  Skip, as suggested" or "You: Watch, Skip was suggested". The settings and the check still say "You:".
- The video's place has the shape 16:9 from the start. Its picture is never wider than the picture itself is.
  *Changed by [spec 006](../../006-video-player/contracts/ui.md): the player stands there, and on a phone under the bar while it is open.*
- Beside columns the page itself does not scroll. The columns fill what the bar, and a message at the bottom, leave of the window.
- *Since [spec 009](../../009-library-search/contracts/ui.md)* a low row with the search stands at the top of the list, and stays there while the
  list scrolls. The button that opens the strip says when it has only a part of the library.
- On a phone held sideways only the bar stays on the screen, and it takes at most a third of the height.

## The gist, in order

*Changed by [spec 005](../../005-gist-tags/contracts/ui.md): the suggestion stands with the tags directly under the title, "Best for …" is in the part
that opens.*

1. Title; channel with its link, length, and at the end of that line **the menu**; on a phone the picture with "Watch on YouTube"
2. TL;DR
3. Suggestion: **Watch**, **Skim** or **Skip**; "Close call"; a chevron; "Best for …"; and when it is open, the reason and the rating
4. Key points: time, text, quote, "worth jumping to", way into the transcript. Between them, in the order of the video, the parts of what watching
   adds that the suggestion marks
5. Notes on missing parts, automatic captions and another language
6. Transcript, on a phone
7. **About this gist** (closed)

**The menu** has what one can do with the whole gist: "Suggest again", "Reprocess" and "Delete" (until v0.5.0 they were buttons at the end).

- Three dots ("More actions") in the first line of the channel, with the dots where the text ends. An item that is not finished has only "Delete".
- An item that failed has "Reprocess" and "Delete", whatever the reason was: it can be gone, for example with a newer version of Winnow. "Retry"
  beside the reason stays for failures that are likely to pass by themselves.
- It opens over the gist and moves nothing. It closes with a choice, with its button, with Escape, and with a press anywhere else.
- "Suggest again" is not there without a suggestion, or after one failed: "Try again" stands beside that message.
- While something is being made again, what cannot be chosen is grey.
- What became of the choice stands directly under that line, above the verdict: "Making this gist again…", why it failed with "Try again", and "Not
  started." with the reason when Winnow could not be asked. A new suggestion says so under the verdict, as before.

**About this gist** has everything about how the gist was made, and nothing that one has to read to use it (until v0.5.0 its parts stood open, or
folded one by one):

- **Added**: when the link was submitted. **Processed**: when this gist was made, which reprocessing changes. Both in the time of the reader's device.
- **Gist by**: model, provider and language. **Suggestion by**: model and provider; left out without a suggestion.
- **What this suggestion was based on**, with the ratings that were considered.
- **What watching adds**: all of it, in the shape of the key points; "filler" as a word and in muted text; "Watching adds nothing beyond this gist.";
  left out if never made.

**The suggestion is short at first:** one verdict, the owner's or else Winnow's, and "Best for …". A pill has no word before it; only screen
readers are told whose it is, and the owner's own has its sign. "Close call" belongs to Winnow's verdict and goes with it. A chevron ("Why, or
change the verdict", or "Choose a verdict" when there is none) at the end of that line, or a tap anywhere on the line, opens the rest below. It is
closed again on the next gist.

- The reason. When the owner's verdict is another one, it begins with "Winnow suggests Skip:".
- **Watch**, **Skim** and **Skip**. Selected is the owner's verdict, or else Winnow's. Pressing the one that Winnow has selected is to agree.
- With a rating, the four ready-made reasons, and "Clear (back to Skip)": it removes the rating, and Winnow's verdict is selected again. The
  watched mark belongs to the video and stays.
- Every tap is saved at once; there is no Save. The line of the verdict says "Saving…", and "Saved" for some seconds once the server has taken it.
- There is no field for the owner's own words, and no button for the watched mark. A tap leaves both as they are.

The page of one rating (`/taste/ratings/{ratingId}`) has the same buttons, saved in the same way, with "Saved" beside its heading. Instead of
"Clear" it has "Remove this rating", which asks first. Words that a rating already has are shown in the list of ratings.

The words for a verdict are the same everywhere. "Worth watching", "Worth skimming" and "Safe to skip" are no longer used.

## States

| Where | State | Shown |
|---|---|---|
| Library | empty | What Winnow does, in a sentence, and the link field |
| Library, gist | loading for more than 300 ms | "Loading…", with the space already taken |
| Library, gist | cannot be loaded | Why, in plain words, and "Try again" |
| Item | not finished | "Waiting in line…", "Reading the captions…", "Writing the gist…" |
| Item | failed | "Couldn't make a gist", the reason, and "Retry" when that can help |
| Item | gone | "This gist was deleted", with a link to the library |
| Suggestion | being made again | The old one, with "Making a new suggestion…" |
| Suggestion | failed | "Winnow could not make a suggestion" or "… a new suggestion", with "Try again" |
| Rating | being saved, saved, not saved | "Saving…"; "Saved" for some seconds; "Not saved", with "Try again". The button goes back to what is saved |
| Watched mark | not saved | "Not saved", with "Try again", at the suggestion |
| Text field | see [data model](../data-model.md#draft) | "Not saved yet", "Saving…", "Saved", "Not saved" |
| Page | connection lost for more than 5 s | "No connection. Trying again…" in the bar |
| Page | session ended with text that is not saved | "You have been signed out", with a link that opens the sign-in in a new tab; at the bottom, always in sight, and covering nothing for good |
| Link field | not a YouTube link | The message at the field; the text stays |
| Sign-in | too many attempts | How long to wait |

## Questions

All are dialogs with the focus on the choice that changes nothing. Escape is that choice.

| Question | Choices |
|---|---|
| Leave without saving? | Stay, Leave without saving |
| Delete "{title}"? For a rated gist: what is kept | Cancel, Delete; "Forget my rating as well" (off) |
| Go back to the default description? Shows it | Cancel, Use the default |
| Forget all {total} ratings? | Cancel, Forget them |
| Remove this rating? On the page of one rating | Cancel, Remove |

## Keyboard and screen readers

- Choosing a gist in the list keeps the focus there, and a polite message names the gist. On a phone, and on a change of page, the focus goes to the
  heading. The tab's title names the gist or page, after a short "W ·" that a narrow tab does not cut off. The library's is "Winnow".
- Going to a moment of the transcript takes the focus to its line. Deleting a gist in the list takes it to the next one.
- The menu has the keys of a menu: Enter, Space or an arrow opens it, the arrows, Home and End move in it, Escape closes it, and Tab goes on from its
  button. Its button has the focus again after a choice. That something is being made again is a polite message, because the menu is closed then.
- Changes of status are polite messages: a video that is finished, with its name, a new suggestion, and the end of a check. Failures of something
  the owner just did are announced at once.
- The open gist in the list and the line that was asked for in the transcript have a bar at their side, not only another colour.
- Buttons for verdicts and reasons say whether they are pressed. The buttons that open a part say whether it is open.
- With reduced motion nothing moves by itself.

## Links to the video

*Changed by [spec 006](../../006-video-player/contracts/ui.md): an ordinary press of a time plays the video in Winnow.*

Ordinary links that open a new tab, or the YouTube app on a phone. Opening one with a tap, a click, the middle button or the keyboard sets the
watched mark. Opening one from the browser's own menu does not, because the page is not told, as today. The mark is shown in
the list of ratings, and only the HTTP API takes it back.

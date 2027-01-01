# Contract: The Settings and the Ratings in the Interface

Changes [spec 004, contracts/ui.md](../../004-interface-rearchitecture/contracts/ui.md#addresses) for these addresses. Everything not named here stays
as it is.

## Addresses

| Address | What it shows | Layouts |
|---|---|---|
| `/settings` | On a phone: "Settings", the list of groups with a line for each, and at the end, small and grey, which Winnow this is. On larger screens it opens the first group, in the place of this address in the history | Phone: one column |
| `/settings/{group}` | One group: above its heading on a phone "All settings", then its name and its sections. An address that is no group says "There is no such page" | Phone: one column. Larger: the list of groups beside it |
| `/settings/taste` | **Your taste**: a sentence on what it is; "In your words", the description; "Your ratings", how many gists were rated and "See your ratings"; "Does it help?", the way to the check; "Take it with you", the export | As above |
| `/settings/adding` | **Adding videos**: as in [spec 008](../../008-add-from-youtube/contracts/adding.md), with "On a computer" and "On an Android phone" as the sections | As above |
| `/taste/ratings` | **Your ratings**: "Back to your taste", a sentence, and the list of the ratings with "Forget all ratings…" at its end, as it stood in the settings. It stays while the page of one rating is open, so that one comes back to the same place | One column |
| `/taste/ratings/{id}` | As before. "Back to your ratings", and after removing the rating that page | One column |
| `/taste/check` | As before. "Back to your taste" | One column |

The server answers every address of the form `/settings/{group}` with the page. Which groups there are only the interface knows.

## The list of groups beside a group

- From the tablet layout on: a column of 14rem on the left and the group at most at reading width, together in the middle of the window. The column
  stays in view while the group scrolls.
- It is a navigation region named "Settings", with a small grey "Settings" above the names of the groups, and at its end which Winnow this is.
- The open group is marked for screen readers as the current page, and seen by its bold name and a line on its left.
- Choosing a group keeps the focus on it and has its heading said, as in the list of gists.

## On a phone

- The list of groups is one box with a row for each group: the name in bold, the line in grey, and an arrow. Each row is at least 60 px high.
- The bar is as on every page: "Winnow" leads to the library, the gear to the list of groups.

## The taste and the ratings

- The taste shows "What you said about N gists. Each rating can be corrected or removed." or, without any, "None yet. Agree with a suggestion on a gist,
  or say what it should have been." Then "See your ratings" in every case.
- The ratings of the taste are read when the taste is opened. If that fails, the section says so and offers to try again.

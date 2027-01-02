# Contract: The Settings and the Ratings in the Interface

Changes [spec 004, contracts/ui.md](../../004-interface-rearchitecture/contracts/ui.md#addresses) for these addresses. Everything not named here stays
as it is. Second round, 2027-01-02 (see the [clarifications](../spec.md#session-2027-01-02)).

## Addresses

| Address | What it shows | Layouts |
|---|---|---|
| `/settings` | On a phone: "Settings", the list of groups with a line for each, and at the end, small and grey, which Winnow this is. On larger screens it opens the first group | Phone: one column |
| `/settings/{group}` | One group: on a phone "All settings" above its heading, then its name and its sections. An address that is no group says "There is no such page" | Phone: one column. Larger: the tabs of all groups above it |
| `/settings/system` | **System**: "Your taste", the description; "Does it help?", the way to the check; "Export", the export of the taste | As above |
| `/settings/ratings` | **Ratings**: a sentence, and the list of the ratings with "Forget all ratings…" at its end. It stays while the page of one rating is open, so that one comes back to the same place | As above |
| `/settings/integrations` | **Integrations**: a sentence, then "Adding videos" as in [spec 008](../../008-add-from-youtube/contracts/adding.md), with "On a computer" and "On an Android phone" under it | As above |
| `/taste/ratings` | Leads to `/settings/ratings`, where the ratings stood for a day | |
| `/taste/ratings/{id}` | As before. "Back to your ratings", and after removing the rating that group | One column |
| `/taste/check` | As before. "Back to the settings", to System | One column |

The server answers every address of the form `/settings/{group}` with the page. Which groups there are only the interface knows.

## The tabs above a group

- From the tablet layout on: "Settings" as large as a heading, the tabs under it, and the group under them, all at reading width in the middle of the
  window. More tabs than fit scroll sideways within their row; the page does not.
- The tabs are a navigation region named "Settings". Each is at least 44 px high. The open one is marked for screen readers as the current page, and
  seen by its darker, bold name and a line under it that lies on the line under the row.
- The group's own heading is there for screen readers only, because the open tab names it.
- Choosing a tab keeps the focus on it and has the group's name said, as in the list of gists.
- Which Winnow this is stands small and grey at the end, under the group.
- The page keeps room for a scroll bar, so that it does not move sideways between a short group and a long one.

## On a phone

- The list of groups is one box with a row for each group: the name in bold, the line in grey, and an arrow. Each row is at least 60 px high.
- The bar is as on every page: "Winnow" leads to the library, the gear to the list of groups.

## Staying aside

- The settings stay as they are while another page is open, as the library does, so that the ratings come back at the same place. System reads the
  description again and Ratings the ratings when they come back. Words that were not saved are given up when the settings are left, after the question.

# Data Model: Search and Filter the Library

**Nothing new is stored in the database, and there is no migration.** Items, gists, verdicts and tags stay as they are. New are an index in the memory
of the server, and the search of a tab in the browser.

## Index (server, in memory)

`LibraryIndex` in `src/Winnow.Core/Search/`. Made from the library, never written anywhere, gone when Winnow stops.

| Part | Content |
|---|---|
| Words | Every different prepared word of the library, once, with a number |
| Items | One entry for each item that is not deleted, newest first |

### Entry of the index

| Field | Content |
|---|---|
| ID | Of the item. Also its place in the order |
| State it was read in | Status, `UpdatedAt`, and whether there is "what watching adds". If one differs, the entry is read again |
| Words in order | Their numbers, with a gap between two texts, so that nothing fits across them |
| Joined forms | Their numbers |
| Tags | Name and key |

The texts themselves are not kept, and neither is which text a word is from. The line of FR-021 is made from the gists of one page, which are read for
that.

Verdicts are not in it: they come from the database with each search.

### Rules of the index

- A search works on one state of the index from its beginning to its end. A new state takes its place as a whole.
- One search at a time brings it up to date. Others wait for that.
- Entries of deleted items go with the next search. Until then nobody can find them, because the database no longer names them.
- About 25 MB for 2,000 gists. The words of deleted gists stay until the index is built anew, at the latest with the next start.

## A request and its answer

The fields are in [contracts/api.md](./contracts/api.md). As types in `Winnow.Core/Search/`:

| Type | Fields |
|---|---|
| `Filter` | words, verdicts, tags, without tags |
| `Found` | IDs of the exact ones, IDs of the similar ones, both newest first |
| `Excerpt` | where it is from, the text, the places of the marked words. In the API it is one of the `matches` |

## The search of a tab (browser)

`ui/src/library/search.ts`, kept in `sessionStorage` under one name.

| Field | Type | Start | Kept |
|---|---|---|---|
| words | text, at most 1,000 characters | empty | yes |
| verdicts | some of Watch, Skim, Skip | none | yes |
| tags | names, in the order in which they were chosen | none | yes |
| without tags | yes or no | no | yes |
| similar ones wanted | yes or no | no | yes, until the search changes |
| filters open | yes or no | no | no |

- **Something is set** when the words have at least one letter or digit, or a verdict, a tag or "Without tags" is chosen.
- What cannot be read, for example from an older version, counts as no search.
- A chosen tag that no gist has any more stays chosen, until the owner removes it.

**States**

```text
              type, choose                      add a video, "Clear", sign out
  not set  ───────────────────►  set  ─────────────────────────────────────────►  not set
                                 │  ▲
                                 └──┘  type, choose, remove one: new list from its top,
                                       similar ones not wanted
```

## Lists in the browser

| List | Loaded | Kept |
|---|---|---|
| The whole library | Always, at least its first page | Until the page is closed |
| Exact ones of the current search | While something is set | Until the search changes and the new answer is there |
| Similar ones of the current search | When there are no exact ones, or the button was pressed | The same |
| Tags on offer | While they are open. Also once with a limit of 1 when the search appears, and again after a change, to know whether there is any tag | As short as the search |

`Library` in `ui/src/api/library.ts` changes all of them. What it does with a change is in
[contracts/ui.md](./contracts/ui.md#when-something-changes).

- The number that is shown comes from the first page of a list, and `Library` counts it up and down with what it puts in and takes out.
- An answer that was on its way while something changed does not undo the change, as today.

# Research: Search and Filter the Library

**Feature**: [spec.md](./spec.md) | **Plan**: [plan.md](./plan.md)

Everything below was tried on 2026-12-31 before it was decided, and the trials are thrown away. For the search itself: 2,000 invented gists of about
1,900 characters each, with 20,209 different words, in SQLite and in PostgreSQL. For the interface: Winnow's own pages with the search built roughly
into them, at six sizes in Chromium, Firefox and WebKit. All times are from the development sandbox with two processor cores.

## R1. Where the search happens

**Decision**: In Winnow itself, in C#, over an index in memory. The database only delivers the texts. No table, no migration, no new package.

**Rationale**: FR-023 asks for the same results with every database, and FR-003 to FR-006 are rules that no database has as they are. With one place for
them, both databases agree by themselves, and the rules can be tested without one.

| 2,000 gists | SQLite | PostgreSQL |
|---|---|---|
| Reading and preparing everything for each search, without an index | 1.8 to 5.8 s | 1.0 to 1.4 s |
| Building the index once | 0.5 to 1.2 s; 2.4 to 4 s when the file was not read before | 0.8 to 1.5 s |
| Asking what has changed, with all verdicts | 5 to 6 ms | 5 to 6 ms |
| Reading one changed gist again | 0.6 to 0.9 ms | 3.7 ms |
| Memory | 25 MB | the same index |

| Typed, 30 searches each | Exact | Similar | Median | Slowest |
|---|---|---|---|---|
| `bbc`, `b.b.c.`, `b b c` | 1 each | 0 | 6 to 16 ms | 58 ms |
| `creme brulee` | 1 | 0 | 10 ms | 21 ms |
| `bread` | 159 | 843 | 4 ms | 17 ms |
| `sourdogh` | 0 | 58 | 6 ms | 8 ms |
| a pasted paragraph of 1,000 characters | 1 | 0 | 216 ms | 330 ms |

SC-002 allows one second. The interface waits 150 ms after the last letter, so there is room for the way to the server and for drawing.

**Alternatives considered**

- *SQLite FTS5 and PostgreSQL's `tsvector`*: two different sets of rules, so the same library would give different results. Neither ignores the full
  stops in "B.B.C." or finds a similar spelling by itself.
- *`pg_trgm` and `unaccent`*: PostgreSQL only, and extensions that the owner of the database may have to allow first.
- *A prepared copy of the text in a column, searched with `LIKE`*: needs a migration, a run over all old gists, and care at every place that writes. It
  cannot do similar spellings, so the index would be needed anyway.
- *The whole library in the browser, searched there*: megabytes on a phone at every start, and FR-023 wants it in the API.
- *Sets of words for each gist, as simple objects*: 99 to 112 MB instead of 25 MB.
- *A search by meaning*: needs a model (FR-008 forbids it).

## R2. How the index stays right

**Decision**: Before each search Winnow asks the database for the ID, the status, `UpdatedAt` and "has what watching adds" of every item, and reads
again only what differs. Verdicts are not in the index: they are read with the same question. One search at a time brings the index up to date, and the
others wait for it.

**Rationale**: It costs 5 to 6 ms and needs no message from the places that write, so none can be forgotten. It also holds after a restart, after a
restored backup, and if there were ever two copies. All places that write were looked at:

| What changes the text or tags of an item | What the question sees |
|---|---|
| Title and channel arrive; the gist and its tags get finished | `UpdatedAt` and the status, in the last step |
| Reprocessing puts a new gist in place of the old one | `UpdatedAt`, in the same transaction |
| "What watching adds" is written later for an old gist | Not `UpdatedAt`, but "has it", which can only go from no to yes |
| Deleting | The item is missing |

The text of a gist is only read for items that are done. Of the others only title and channel are searched.

**At the start** the index is built in the background, so that the owner's first search does not wait for the slow first reading. A search that comes
earlier waits for the same work. If it fails, that is logged without any text, and the next search tries again.

**Alternatives considered**: *telling the index about each change through the events for the open pages* (a forgotten one would stay wrong until the
next restart); *reading everything again every few minutes* (a new gist could not be found at first).

## R3. What counts as the same word

**Decision**: Text and typed words go through the same preparation, which is described in [contracts/matching.md](./contracts/matching.md). In short:
Unicode's compatibility form without accents, lower case, a small table for letters that Unicode does not take apart (ß, æ, œ, ø, đ, ð, þ, ł, ı, ħ, ŧ),
and marks as places where a word can be cut. A word with marks is kept both joined ("bbc") and in its parts ("b", "b", "c").

**Rationale**: "bbc", "b.b.c." and "B.B.C." meet at the joined form, and "wi fi" and "Wi-Fi" at the parts. Three rules came from the trial:

- **A single letter with another word after it is a whole word.** As a beginning, the "b" of "b b c" is in every gist: all 2,000 were found.
- **Single letters in a row are one word.** With the first rule alone, "b b c" still found 575 gists, because "b" and a word with "c" are often
  somewhere. Now it finds the one with "B.B.C.".
- **"+" and "#" are kept at the end of a word, and the word is also kept without them.** So "c#" finds only "C#", and "c" finds it too.

**Alternatives considered**: *cutting words back to their stem* ("baking" finds "bake"): a different set of rules for each language, and the beginning
of a word already covers most of it. *The database's or .NET's comparison without accents*: compares whole texts, not beginnings, and .NET's depends
on the language data of the machine.

## R4. Similar spellings

**Decision**: The number of single mistakes between two words, where two swapped neighbours count as one (optimal string alignment). One mistake is
allowed for 4 to 7 letters, two from 8 on. From 5 letters on, the beginnings of words are compared as well. Each typed word is compared with the
20,000 different words of the library and not with the texts.

**Rationale**: Random mistakes of all four kinds, in words of the invented library:

| Typed letters | Right word found | Other words that are similar too, median and 9 of 10 | With beginnings also at 4 letters |
|---|---|---|---|
| 4 | 197 of 197 | 2, up to 12 | 11, up to 65 |
| 5 to 7 | 232 of 232 | 1, up to 5 | the same |
| 8 and more | 236 of 236 | 1, up to 3 | the same |

Beginnings are needed because results come while typing: "sourdg" finds 58 gists with them and none without. For four letters they find too much.

"bread" has 159 exact and 843 similar results. That confirms the owner's decision not to mix them (FR-007).

**Alternatives considered**: *shared groups of three letters* (trigrams): a single mistake in a short word changes almost all of them. *How a word
sounds*: made for English names. *Suggesting another word* ("Did you mean…"): one press more, and with several words it is not clear which one is
meant.

## R5. The search travels in the body of a request

**Decision**: `POST /api/v1/items/search` and `POST /api/v1/tags/search`, although nothing is changed by them. `GET /api/v1/items` stays as it is.

**Rationale**: FR-022 forbids that what is searched for gets into a log. Winnow writes the address of each request to its log. In a trial with the real
app, a word in the address (`?q=`) was in the log twice, and a word in the body was not there at all. (There was no such operation yet, so a test looks
at the finished one, with mistakes in the request as well.) The log of a proxy in front of Winnow, which Winnow cannot change, usually has the address
too.

A POST needs the token against forged requests, which the interface sends with every POST already.

**Alternatives considered**: *GET, and leaving these lines out of the log*: does not help with the proxy, and takes away what is needed to find other
faults. *The method `QUERY`*: made for this, but proxies and tools do not all know it yet.

## R6. Exact and similar ones are two lists

**Decision**: A request asks for one of them, and every answer has the number of both. The interface asks for the similar ones when there are no exact
ones, or when the owner presses the button. Once they are shown they stay until the search is changed.

**Rationale**: Each list has its own order by date and its own "older ones", so a page never has both, and FR-007 cannot be broken by a mistake in a
row.

**Alternatives considered**: *one list with a mark in each row*: newest first would mix them, or the order would need a second rule. *One answer that
decides by itself*: the next page would have to remember what was decided.

## R7. The list while something changes

**Decision**: The whole library stays loaded beside the search, with its first page at least. `Library` stays the only place that changes lists, and
now changes all that are loaded:

- An item that is in the found list is replaced where it stands, also when it does not fit any more (FR-019).
- One that is not there is asked for by its ID (`item` in the request). If it fits, it comes in at its place, and the number goes up.
- A deleted one goes, and the number goes down.

**Rationale**: Only the server knows the rules, so the page never decides whether something fits. The whole library in the background tells whether
there is anything to search, is there at once when the search is cleared, and has the state of new videos, so that a finished one is announced
although the search hides it. For this the announcing moves from the rows to `Library`.

**Alternatives considered**: *reading the found list again at each change*: rows would disappear under the owner's finger, which FR-019 forbids. *The
same rules a second time in TypeScript*: two places that would drift apart.

## R8. Where the search is kept

**Decision**: In `sessionStorage`, and not in the address. Signing out deletes it.

**Rationale**: It belongs to its tab, survives loading the page again, and leaves no trace in the browser's history or in a log. Tried in all three
engines: a gist that is opened in a new tab with the middle button or with Ctrl starts without the search, and after loading again it is still there.

Spec 004 forbids the interface to use the browser's storage at all, and a test looks for it. The reason is 004 FR-025: text that the owner typed and did
not save must not be kept. A search is nothing that waits to be saved, so the rule gets one exception: `search.ts` may use `sessionStorage`, and no other
file may. The test that nothing typed on a gist is in any storage stays as it is.

Known limit: "Duplicate tab" in the browser copies the search as well. That is what the owner asked the browser for.

**Alternatives considered**: *the address* (`/?q=…`): every letter would be a step for "Back" or had to be hidden from it, the words would be in history
and logs, and a link to a search is not wanted (spec, not part of this). *Only in the page's memory*: gone after loading again (FR-017).

## R9. The search on the screen

*Changed after the owner had tried it (2026-12-31): the field and one button "Filters" are one low row that is always there, and verdicts and tags open
together below it. See spec.md, "After the owner tried it", and [contracts/ui.md](./contracts/ui.md). What follows is how the first version was found;
its measurements belong to that version. The flat labels and the panel that does not grow were kept.*

**Decision**: As in the rough version: the field, then the three verdicts as one group with "Tags" beside it, then, when something is set, a line with
the number, the chosen tags and "Clear". The tags open in place, not in a window. Details are in [contracts/ui.md](./contracts/ui.md).

**Rationale**: Measured at 320, 360, 820, 1280, 1440 and 2560 px, in the three engines with the same result: nothing scrolls sideways, the verdicts and
"Tags" fit in one row everywhere, also in the column of 320 px, and no control is smaller than 44 × 44 px.

| Whole gists on the first screen | Search closed | Open, nothing set | Words, verdict and tag set |
|---|---|---|---|
| Phone, 360 × 640 | 4, as in v0.8.0 | 3 (SC-008 asks for 2) | 1, with the line of FR-021 in each row |
| Phone, 320 × 640 | 3 | 2 | 1 |
| Tablet, 820 × 900 | always open | 6 | 3 |
| Laptop, 1280 × 800 | always open | 4 | 2 |

The search takes 121 px, 173 px with the line, and 360 px with the tags open. Two things were wrong in the rough version and are settled in the
contract: the extra line filled three lines in the narrow column, so it gets at most two; and the list of tags ended with a whole row, so nothing
showed that it goes on.

**Many tags**: the owner found the tags of the rough version too tall. Three ways were tried with 140 invented tags, with the same result in the three
engines:

| | Whole tags in the open panel, 360 px and 320 px | Height of 50 tags at 360 px |
|---|---|---|
| Boxes with a border, 44 px | 9 and 7 | 794 px |
| Flat labels, 44 px to press | 9 and 7 | 704 px |
| Flat labels, 34 px to press | 12 and 10 | 544 px |

The owner chose the second: it looks lighter, and the rule of 44 px for every control (004 FR-008) stays without an exception. However many tags there
are, the panel does not grow. The 50 most frequent can be scrolled to, the rest is found by typing, and each chosen tag leaves only those that go with
it.

**With the phone's keyboard open**, about 370 of 640 px are left, if it is 270 px high. In the rough version the first result began at 338 px, so
almost nothing of it was visible while typing. With the search directly under the bar, and the field for a link scrolled out above it, it begins at
229 px, and title, channel and the extra line are visible. How it feels is for the owner's phone to say (quickstart §3).

**Alternatives considered**: *one button "Filter" that opens everything*: a press more for a verdict, which is the most used filter. *The verdicts as
separate buttons*: at 288 px "Tags" goes to a second row. *Tags in a window over the page*: hides the list that they change.

## R10. The line that shows why

**Decision**: The server chooses the piece and says where the found words are in it. It takes the tag if all missing words are in one. Otherwise it
takes the part of the gist with most of the words that title and channel do not have, and among equal ones the first in the order of the gist. The
piece begins at most 20 characters before the first of these words, and is at most 120 characters long.

**Rationale**: Only the server knows why something matched, and other clients get the same (FR-023). In the narrow column about 25 characters fit in one
line. With more before the word, it would be cut off.

**Alternatives considered**: *the page looks for the typed letters itself*: fails for "bbc" in "B.B.C." and for similar spellings.

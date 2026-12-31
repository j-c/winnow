# Feature Specification: Search and Filter the Library

**Feature Branch**: `009-library-search`

**Created**: 2026-12-31

**Status**: Implemented (2026-12-31), released as v0.9.0; what was tried is in [validation.md](./checklists/validation.md). SC-001 is open until the owner
has tried it with their own library

**Input**: User description: "next spec is a search & filter on the gist list. I want to be able to pick gists based on tag, verdict, or even keywords.
fuzzy match if possible, also being able to tolerate imprecision in punctuation (e.g.: "bbc" should match "B.B.C.", regular letters should match their
accented version)."

## Clarifications

### Session 2026-12-31

- Q: Are transcripts searched as well? → A: Not in this feature, but eventually: in talks and lectures above all, to get a direct quote.
- Q: Does pressing a tag on a gist lead to the list with that tag? → A: No change for now. That is thought about later.
- Q: When are gists shown that only have a similar spelling of a typed word? → A: Only when nothing fits exactly. Otherwise a button at the end of the
  results offers them.
- Q: Are the field and the filters always in sight on a phone? → A: No. A search button in the bar at the top opens them, and they stay open while
  anything is set. (Replaced below.)
- Q: Do two chosen tags show the gists that have both, or those that have at least one? → A: Those that have both. Each tag makes the list shorter.
- Q: What happens to a search when the owner adds a video at the link field or by sharing it? → A: It is cleared, so that the new video is at the top of
  the whole library.
- Q: Do two chosen verdicts show the gists of both? → A: Yes. Several verdicts widen the list.
- Q: In which order are results? → A: Newest first. That is looked at again after some use.

After the owner tried it, the same day. This replaces the answer about the phone above:

- Q: How much of the search is always in sight? → A: In every layout a small box for words, and nothing else. A button beside it opens the filters,
  verdicts and tags together.
- Q: How large are its controls? → A: Smaller than the others of Winnow.

## User Scenarios & Testing *(mandatory)*

In this spec, **searching** means typing words, and **filtering** means choosing verdicts or tags. The **list** is the library as it stands on a phone's
first page, in the left column of a large screen, and in the strip and the dialog of a tablet.

### User Story 1 - Find a gist by words that I remember (Priority: P1)

I know that I had a gist about baking bread in the mountains, some weeks ago. I type "sourdough" at the top of the list. With each letter the list gets
shorter, and there it is. I don't have to remember how the title was written, or whether the word was in the title at all.

**Why this priority**: Today the only way to an older gist is to scroll until it comes. That gets worse with every gist, and keywords are the only one of
the three ways that works for every gist, whether it has tags and a verdict or not.

**Independent Test**: In a library of several pages, search for a word from the title of an old gist, for one from its TL;DR, and for one that is
written with accents and full stops. The gist is found each time without scrolling.

**Acceptance Scenarios**:

1. **Given** a gist far down in the library, **When** I type a word from its title, **Then** the list shows that gist while I am still typing, and only
   gists that have the word.
2. **Given** a gist whose title does not have the word, but whose channel, tags, TL;DR or key points do, **When** I type it, **Then** the gist is found.
3. **Given** a gist with "B.B.C." in its title, **When** I type "bbc", **Then** it is found. **Given** one with "BBC", **When** I type "b.b.c.", **Then**
   it is found as well.
4. **Given** a gist about "Crème brûlée", **When** I type "creme brulee", **Then** it is found. **Given** one with "creme brulee", **When** I type "crème
   brûlée", **Then** it is found as well.
5. **Given** I type two words, **Then** only gists that have both are shown, wherever in the gist each of them is, and in whichever order.
6. **Given** I type the beginning of a word, **Then** gists with the whole word are found.
7. **Given** nothing in the library has my words, **Then** the list says so, and I can clear the search with one press.
8. **Given** I clear the search, **Then** the whole library is there again, newest first.
9. **Given** the library in any layout, **Then** one row with the field for words stands above it, also after I scrolled down, and the filters are
   closed. **When** I press the button beside the field, **Then** the verdicts and tags open below it, and the next press closes them.

---

### User Story 2 - Show only the gists of a verdict (Priority: P2)

I have an hour and want to watch something. I choose "Watch" above the list, and see only what is worth watching. Another day I have ten minutes, and
choose "Skim".

**Why this priority**: The verdict is what Winnow is for, and choosing one is a single press. It needs nothing from the other stories.

**Independent Test**: In a library with all three verdicts, some of them corrected by the owner, choose each verdict and compare the list with what the
rows showed before.

**Acceptance Scenarios**:

1. **Given** a library with all verdicts, **When** I choose "Watch", **Then** only gists whose row shows Watch are in the list, newest first.
2. **Given** a gist for which Winnow suggests Skip and I said Watch, **When** I choose "Watch", **Then** it is there. **When** I choose "Skip", **Then** it
   is not.
3. **Given** "Watch" is chosen, **When** I choose "Skim" as well, **Then** the gists of both are in the list.
4. **Given** I have chosen nothing, **Then** every item is in the list, whatever its verdict, as today.
5. **Given** "Skip" is chosen and a gist from it is open, **When** I change its verdict to Watch, **Then** the gist stays open, and its row stays where it
   is with the new verdict, until I change what I search for or load the page again.

---

### User Story 3 - Show only the gists of a tag (Priority: P2)

I want everything that I have about baking. I open the tags above the list, see "baking" with a 14 beside it, and choose it. Then I choose "sourdough" as
well, and four are left.

**Why this priority**: Gists have had tags since spec 005 so that they can be found and grouped by them, and nothing uses them yet.

**Independent Test**: In a library with invented tags, choose one from the offered tags, then a second one, and compare the list and the numbers with the
gists that have them. Find the gists without tags.

**Acceptance Scenarios**:

1. **Given** gists with tags, **When** I open the tags, **Then** I see the tags of my library, the most frequent first, each with its number of gists.
2. **Given** many tags, **When** I type a part of one, **Then** only those that fit are offered, with the same tolerance as in User Story 1.
3. **Given** I choose a tag, **Then** only gists that have it are in the list.
4. **Given** a tag is chosen, **When** I choose another one, **Then** only gists that have both are left, and I was offered only tags with which at least
   one gist is left.
5. **Given** gists from before spec 005 that have no tags, **When** I open the tags, **Then** "Without tags" is offered with their number, and choosing it
   lists them, so that I can reprocess those that I care about.

---

### User Story 4 - Narrow it down, read, and come back (Priority: P2)

I choose "Watch", then "baking", and type "rye". Three gists are left. I read the first, go back, and read the second. The three are still there, in the
same place. When I am done, one press brings the whole library back.

**Why this priority**: The three ways are worth more together, and a search that is gone after opening the first result has to be typed again for the
second.

**Independent Test**: In each of the four layouts, set words, a verdict and a tag, open two of the results one after the other, turn or resize the window
in between, reload the page, and then clear everything at once.

**Acceptance Scenarios**:

1. **Given** words, a verdict and a tag, **Then** only gists that fit all of them are in the list, and I can see what is set and how many gists there are.
2. **Given** a search on a phone, **When** I open a gist and go back, **Then** the same results are there, at the place where I was.
3. **Given** a search on a large screen, **When** I choose one gist after another, **Then** the list stays as it is.
4. **Given** a tablet with a gist open, **When** I look at the strip, **Then** it has only the gists that were found, and shows that it is not everything.
5. **Given** a search, **When** I reload the page or the layout changes, **Then** the search is still set.
6. **Given** several things are set, **When** I remove one, **Then** the others stay. **When** I press "Clear", **Then** all are gone.
7. **Given** a search is set, **When** I add a video at the link field or by sharing it, **Then** the search is cleared, and the new video is at the top of
   the whole library.

---

### User Story 5 - Find it although I mistyped (Priority: P2)

I type "sourdogh". There is no such word in my library. Winnow shows me the gists about sourdough and says that it is showing a similar spelling.

**Why this priority**: On a phone I mistype often, and names in particular are not always spelt in a gist as I would spell them. The other stories work
without it, so it can be left out if it turns out to do more harm than good.

**Independent Test**: Search with a missing, an additional, a wrong and two swapped letters. The gist is found each time and marked as similar. Then
search for a word that is spelt correctly, and find no similar ones among the results.

**Acceptance Scenarios**:

1. **Given** no gist fits what I typed, **When** some fit with a similar spelling, **Then** these are shown, and the list says that they are similar and
   not exact.
2. **Given** gists that fit exactly, **Then** only these are shown, and at their end I am offered those with a similar spelling, if there are any.
3. **Given** a word of three letters or fewer, **Then** nothing similar is shown or offered for it.
4. **Given** neither exact nor similar ones, **Then** the list says that nothing was found.

---

### User Story 6 - See why a gist was found (Priority: P3)

I search for "rye" and get a gist whose title says nothing about it. Under the title a short line shows the key point that mentions rye.

**Why this priority**: Without it, a result that does not show my word looks like a mistake, most of all with a similar spelling. The search is usable
without it.

**Independent Test**: Search for a word that is only in a tag, one that is only in a key point, and one that is in the title. The first two rows say where
it is, and the third looks as always.

**Acceptance Scenarios**:

1. **Given** a gist that was found by something that its row does not show, **Then** the row has one more line, with the tag or with the piece of text
   around the word.
2. **Given** a gist whose title and channel have all my words, **Then** its row looks as it does without a search.
3. **Given** the search is cleared, **Then** no row has such a line.

### Edge Cases

- Only punctuation or spaces are typed: that is no search, and the whole library is shown.
- Signs that belong to a name: "C#" finds "C#", and not every word with a C. Whoever types only "C" finds it as well.
- Punctuation in numbers follows the same rule: "1000" finds "1,000". That "15" finds "1.5" as well is accepted.
- Letters that are more than a letter with an accent: "strasse" finds "Straße", and "smorrebrod" finds "Smørrebrød".
- Writing without spaces between words, such as Japanese or Chinese: what was typed is found wherever it stands, and not only at the beginning of a word.
- A link to a video is pasted into the search field: it is searched for like any other text and usually finds nothing. It is never added.
- A whole paragraph is pasted: Winnow stays usable, and shows what has all of its words, which is usually nothing. The field takes 1,000 characters.
- I type faster than Winnow answers: the list always ends with the results for what stands in the field, and never with older ones.
- Winnow answers while I press a tag, and other tags are offered then: the press counts for the tag that I pressed, and the tags change after it.
- Winnow cannot be reached while I search: the list says so and offers to try again. What I typed stays.
- A video that is waiting, in progress or failed has no verdict and no tags, and at first no title. It is found by words as soon as it has a title, and is
  left out when a verdict or a tag is chosen.
- A gist without a suggestion, because that failed: it is left out when a verdict is chosen, unless the owner gave it one.
- A gist gets finished, or new tags or a new text, while a search is set: it comes in at its place in the order if it fits. If it was there and does not
  fit any more, it stays until the search is changed or the page is loaded again.
- A video finishes or fails that the search leaves out: that is still announced, as today.
- The open gist is not among the results: it stays open, and no row is marked.
- A gist is deleted from the results: its row goes, the number changes, and the focus goes to the next row, as today.
- The last gist with a chosen tag is deleted: the tag stays set, the list says that nothing was found, and it can be removed or cleared.
- A video is added with the browser button while a search is set in another tab: that tab keeps its search, and the video comes in only if it fits.
- A link that is already in the library is submitted: its gist opens, as today, and the search stays.
- Two tabs are open: each has its own search.
- The library is empty: there is nothing to search, so neither the field nor the button for the filters is shown. Without any tag in
  the library, tags are not offered.

## Requirements *(mandatory)*

### Functional Requirements

**Searching by words**

- **FR-001**: The list MUST have a field for words. An item is found when each word is in its title, its channel, its tags, its TL;DR, its key points
  with their quotes, or in what watching adds, apart from filler. The words MAY be in different places and in any order.
- **FR-002**: The beginning of a word MUST be enough, except for a single letter with another word after it, which counts as a whole word only. Results
  MUST come while the owner types, without pressing anything.
- **FR-003**: Upper and lower case MUST NOT matter. Letters MUST find their accented versions and the other way round, also where a letter is usually
  written with others ("ß" as "ss", "ø" as "o", "æ" as "ae").
- **FR-004**: Punctuation MUST NOT be needed. A mark within a word counts as if it were not there or as a space, both in what is typed and in the gist:
  "bbc", "b.b.c." and "b b c" find "B.B.C.", and "wifi", "wi-fi" and "wi fi" find "Wi-Fi". Single letters typed one after another count as one
  word, so that "b b c" does not find everything with a "b" and a word that begins with "c".
- **FR-005**: "+" and "#" directly after a letter are part of the word. They MUST be there when they were typed, and are not missed when they were not.
- **FR-006**: A word is **similar** when it differs from the typed one by one missing, additional, wrong or swapped letter, for typed words of four to
  seven letters, and by up to two for longer ones. From five typed letters on, the beginning of a word is compared as well. Words of up to three letters
  have no similar ones. An item is similar when each typed word is in it exactly or similarly, and at least one only similarly.
- **FR-007**: Similar items MUST be shown at once only when nothing fits exactly. Otherwise a button at the end of the results MUST offer them, if there
  are any, and they MUST be shown only when it is pressed. They MUST always be named as similar, and MUST NOT stand among the exact ones.
- **FR-008**: All items in the library MUST be found, also those from before this feature, without reprocessing them. Searching MUST NOT use a model or
  send anything to another service.

**Choosing verdicts and tags**

- **FR-009**: The owner MUST be able to choose one or more of Watch, Skim and Skip. The verdict of a gist is the one that its row shows: the owner's, or
  else Winnow's. A gist fits when it has one of the chosen verdicts.
- **FR-010**: The owner MUST be able to choose one or more tags. A gist fits when it has all of them, so each tag makes the list shorter or leaves it as
  it is.
- **FR-011**: The tags on offer MUST be those of all gists that the list has at the moment, also of those further down, each with its number of gists,
  the most frequent first and then by the alphabet. The owner MUST be able to narrow them by typing, by the rules of FR-002 to FR-004. Gists without
  tags MUST be on offer as "Without tags" with their number, which cannot be combined with a tag.
- **FR-012**: Words, verdicts and tags MUST work together: an item fits when it fits all three.
- **FR-013**: Winnow MUST NOT set, change or suggest a filter by itself, and MUST begin without one. The verdict stays advice (001 FR-012b): only the
  owner's own choice leaves gists out of the list.

**The list**

- **FR-014**: Results MUST be newest first, like the library, and older ones MUST follow while scrolling. Rows MUST look and work as they do without a
  search, apart from FR-021.
- **FR-015**: While anything is set, the list MUST show what is set and how many gists were found, exact and similar ones apart, without anything
  having to be opened. Each verdict and tag MUST be removable by itself, and everything together with one press. The strip of the tablet layout MUST
  have the same gists and MUST show that it is not the whole library.
- **FR-016**: When nothing is found, the list MUST say so and offer to clear the search. This MUST NOT look like an empty library.
- **FR-017**: The search MUST stay while gists are opened, on the way back, when the layout changes, and when the page is loaded again. It belongs to its
  tab, and a new tab MUST begin without one. The owner's place in the results MUST be kept as it is kept in the library (004 FR-012, FR-028). After
  a change of the search the list MUST begin at its top. Going back in the browser MUST NOT go through what was typed letter by letter.
- **FR-018**: A search MUST NOT close, change or open a gist, or stop a video that is playing. A gist that is open stays open when it does not fit.
- **FR-019**: A row whose gist does not fit any more, because its verdict, tags or text changed, MUST stay in its place and show the change, until the
  search is changed or the list is loaded again. Until then it counts as found. A deleted gist MUST go at once, and is no longer counted.
- **FR-020**: When the owner adds a new video at the link field or by sharing it, the search MUST be cleared, so that the video is at the top of the list
  (001, 004 User Story 2, 008 FR-009). The filters MUST be closed then. What was added in any other way MUST NOT change the search.
- **FR-021**: A row that does not show where all of the words were found MUST have one more line that does: the tag, or a short piece of the text with the
  word marked, and not by colour alone. Only one such line MUST be shown for each row, and none without words. Text MUST be shown as it is in the gist.

**Everything else**

- **FR-022**: What is searched for MUST NOT be stored by Winnow beyond the tab, written to its log, or used for the owner's taste.
- **FR-023**: Everything in this feature MUST be possible through the documented HTTP API, with the same rules, results and authentication (004 FR-033).
  With every database that Winnow supports, the same library MUST give the same results.
- **FR-024**: Everything MUST work in all four layouts and on a screen 360 px wide without scrolling sideways, with controls of at least 44 × 44 px (004
  FR-008), except those of the search on a computer without a touch screen: 32 × 32 px are enough there. The field for words and the one for links
  MUST NOT be mistaken for each other: each has a visible label or sign of its own.
- **FR-024a**: In every layout the field for words MUST always be there at the top of the full list, in one row, also after scrolling and when a tablet
  shows that list over the page. The filters MUST be closed at first, and one button in that row MUST open and close them. A verdict or tag that is
  chosen MUST be visible, and it MUST be possible to take it away, while they are closed.
- **FR-025**: Everything MUST be usable with the keyboard and a screen reader, and MUST meet WCAG 2.2, level AA, in light and dark (004 FR-032). The number
  of results MUST be told politely once the owner stops typing. The focus MUST stay in the field while results come.
- **FR-026**: Tests, examples and pictures MUST use invented gists, tags and searches, never any from a real person's copy (constitution, Principle VI).

### Key Entities

- **Search**: The words, verdicts and tags that are set in one tab. It is not part of the library and is not stored with it.
- **Item** and **Gist** (from 001), **Verdict** (003) and **Tag** (005) stay as they are. What this feature needs to find them quickly MAY be stored
  beside them, is made from them, and goes with them when a gist is deleted.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: In a library of 500 gists, an owner who remembers one word of a gist has it open within 15 seconds, without scrolling through the library.
- **SC-002**: In a library of 2,000 gists, 19 of 20 searches show their results within 1 second of the last letter or press.
- **SC-003**: In a test list of at least 50 pairs of spellings that differ in case, accents or punctuation, each spelling finds the other in 100%.
- **SC-004**: In a test list of at least 50 words of four letters or more, each with one mistake that does not make it another word of the library, 100%
  find the gist with the right word as a similar one. In no search does a similar item stand among the exact ones.
- **SC-005**: For every combination of verdicts, up to two tags and a word in a test library of several pages, the list has exactly the gists that fit:
  none is missing, none is there twice, and the numbers are right.
- **SC-006**: After opening ten results one after the other, in each of the four layouts, the search is unchanged and the list is at the same place.
- **SC-007**: After an update from v0.8.0, 100% of the gists that were there before are found by a word of their title and by one of their TL;DR.
- **SC-008**: The search takes at most 50 px from the list of v0.8.0 while its filters are closed. With them open and nothing set, at least one whole gist
  is visible on a phone of 360 × 640 px, as long as its keyboard is closed.
- **SC-009**: An automated accessibility check finds no violation of WCAG 2.2 A or AA in any state of the list, in light or dark.

## Assumptions

**Decided by the owner** (Clarifications)

- **The transcript is not searched yet.** Only what the gist itself says counts, with the quotes of its key points. The owner wants to find direct quotes
  in transcripts later. That is another task than finding a gist: its result is a passage with its time, and not a row of the list. A transcript also
  has thousands of words, so in this list almost every common word would find many videos that only mention it. It is in the
  [backlog](../../docs/backlog.md#searching).
- **Pressing a tag on a gist does what it does today** (005 FR-015): it opens the line. Tags are chosen above the list. If that
  changes, the tags on a gist need an area of 44 × 44 px and a tap of their own (005, Assumptions).
- **Similar spellings stay out of the way** when there are exact results (FR-007). In whole texts, common words differ from each other by one letter
  ("bread" and "break"), so mixing them in would bury what was typed correctly. The price is accepted: a name that is misspelt in some gists only shows
  the exact ones at first.
- **Only the field for words is always there** (FR-024a). Verdicts and tags are needed less often, and take much more room. On a phone the price is one row
  above the first gist, below the field for a link.
- **Several tags narrow the list** (FR-010). The price is accepted: gists with one of two near duplicates ("ai" and "artificial intelligence") cannot be
  listed together until tags can be joined, which is in the [backlog](../../docs/backlog.md#tags).
- **Adding a video clears the search** (FR-020). Whoever adds a video wants to see it, and a new one fits no filter at first.
- **Several verdicts widen the list** (FR-009), although several tags narrow it. A gist has only one verdict, so two at once could never both fit.
- **Newest first also in a search** (FR-014), not the best match first. The library has had one order since 001, and a search that narrows with each
  letter rarely needs another one. The owner wants to look at this again after using it for a while.

**From the inputs**

- "Fuzzy match if possible" is User Story 5, on its own, so that it can be tuned or left out without touching the others.
- Winnow finds words, not meanings: "bread" does not find a gist that only says "loaf". A search by meaning would need a model and is not part of this.
- The library has up to some thousand gists. One owner and one copy, as in every spec before.
- Tags are made by the model, in English. Near duplicates among them are possible (005).

**Not part of this feature**

- Searching transcripts, and pressing a tag on a gist to search for it (Clarifications).
- Saved searches, a search history, and a link that opens a search.
- Filters by channel, length, date, close call, watched mark, or whose verdict it is. A channel can be found by its name.
- Other orders than newest first, grouping under headings, and choosing several gists to do something with them.
- A keyboard shortcut for the search. Shortcuts get a spec of their own (004 FR-004).
- Searching the ratings on the settings page, and searching YouTube.

**What this changes in earlier specs** (to be noted there when it is built)

- 001 FR-012b (nothing is hidden or filtered by the verdict): still holds for Winnow itself; the owner can now filter.
- 004 User Story 2, scenario 9, and its assumption that search comes later; 004 FR-011 (the list beside a gist is the whole library).
- 004 FR-025 (typed text that is not saved is not kept): still holds. A search is not such a text, and is kept in its tab.
- 005 FR-018 (no tags in the list): still holds without a search; during one, a tag can stand in the line of FR-021.
- 008 FR-009 (a shared video is shown in the library): also clears the search.

# Contract: Web Interface

Changes the [contract of spec 004](../../004-interface-rearchitecture/contracts/ui.md). Everything that is not named here stays. Measurements are in the
[research](../research.md#r9-the-search-on-the-screen).

## Where the search stands

One row at the top of the full list: the field for words, and the button for the filters. It is 48 px high, with a line below it, and stays in sight
while the list scrolls.

| Layout | Place |
|---|---|
| Phone | Below the field for a link, and directly under the bar after scrolling |
| Tablet, no gist open | At the top of the list |
| Tablet, gist open | In the strip only a sign; the row itself at the top of the list in the dialog |
| Laptop, desktop, 21:9 | At the top of the list column |

With an empty library it is not there. What is below the row, the filters and what is set, scrolls away with the list.

## The search, from top to bottom

1. **The field**: a magnifying glass and "Search your gists" in it, and the same words as its label. With words in it, an × ("Empty the field") that
   leaves the focus there. It takes 1,000 characters. The search key of a phone's keyboard puts the keyboard away. The field for a link keeps its
   chain and its own label.
2. **The button for the filters**, "Filters", beside it: a picture of sliders. It has a dot while a verdict or tag is chosen.
3. **The filters**, closed at first and after loading the page: **Watch | Skim | Skip** as one group, each on or off, and below it the tags. A press on
   the button opens and closes them. When they are open but scrolled away, a press brings them back instead. They stay open after a choice, and
   in another layout. Without any tag in the library only the verdicts are there.
4. **What is set**, only while something is: "3 gists", each chosen verdict and tag with an ×, and "Clear" at the right. While the filters are open, the
   verdicts are not repeated, because their buttons show them. The words stand in the field.

**Sizes.** The field, the buttons and the verdicts look 32 px high, tags 26 px, all with small text. The text of a field is 16 px on a touch screen,
because an iPhone zooms in otherwise. What can be pressed is 44 × 44 px (004 FR-008), and only on a computer without a touch screen as small as it looks:
32 px.

**The number**

| Found | The line says |
|---|---|
| Exact ones | "3 gists", "1 gist" |
| Exact ones, and similar ones are shown | "3 gists, 12 with a similar spelling" |
| Only similar ones | "12 gists with a similar spelling" |
| Nothing | "0 gists" |

## Tags

- They are part of the filters. A field "Find a tag", then the tags with their numbers, each on or off.
- **They look flat**, like the tags of a gist: a grey label 26 px high without a border, 13 px text, the number in a quieter colour. A chosen one
  is inverted, with its number in the same colour as its name. From row to row they stand 44 px apart, and 32 px on a computer without a touch
  screen, which is what can be pressed.
- Chosen ones come first, in the order in which they were chosen. The interface puts them there, and shows one that no gist has any more with 0.
- At most three and a half rows are visible, and the rest scrolls, so that one can see that there is more. With more than 50: "120 more. Type to find
  them."
- "Without tags" with its number is the last one, while nothing is typed there. With a chosen tag it has no gists and is not there, and the other
  way round.
- While one of them is held down, with a mouse or a finger, they all stay where they are. What an answer changes is shown after the press.
- Nothing fits: "No tag like this."

## The list

- **Rows** are the same as without a search, with one more line where it is needed: a piece of text with the found words in bold on the yellow of the
  current key point, or "Tag: " and the tag, marked in the same way. At most two lines, the rest is cut off.
- **Exact ones first.** At their end, if there are similar ones: "Show 12 with a similar spelling". Pressing it puts them below, under the heading
  "Similar spelling", and moves the focus to that heading.
- **Only similar ones**: the heading "Nothing fits exactly. Similar spelling:" above the first.
- **Nothing**: "No gist fits this search." and a button "Clear the search". Never the words of the empty library.
- **While results are on their way** the earlier ones stay. After 1 second without an answer, "Loading…" stands in the line of the number.
- **While something is held down**, with a mouse or a finger, they stay as well. What an answer changes is shown after the press, and a phone goes to the
  start of the list only then. So the press counts for what was pressed.
- **A failure**: "The search did not work." with the reason and "Try again", in place of the rows. What was typed and chosen stays.
- The list starts at its top after each change of the search. Its place is kept as in the library (004 FR-012, FR-028).
- An older answer never replaces a newer one.

## On a phone

- From the first letter on, and when the filters open, the page is scrolled so that the row stands **directly under the bar**. That is the height of the
  field for a link, which is one move of the finger away. So the title of the first result is visible above the keyboard. The page stays long enough
  for that, whatever is found or has the focus.
- A change of the search brings the page to the same place, as the top of the list. When a video was added, the page goes to its real top.

## The strip on a tablet

- It has the same gists, exact ones first and then similar ones, if they are shown.
- While something is set, the button that shows the list has a magnifying glass and the number instead of its usual sign. Its name is "Show the list, 3
  gists found", or with only similar ones "Show the list, 12 gists with a similar spelling".

## When something changes

| What | The list |
|---|---|
| A verdict, tag or text of a found gist changes | The row stays and shows it. The number stays |
| Something that was not found now fits | It comes in at its place by date. The number goes up. The rows on the screen do not move (004 FR-024) |
| A found gist is deleted | Its row goes, the number goes down, the focus goes to the next row |
| A video is added at the link field or by sharing | The search is cleared, and the filters are closed. The new video is at the top |
| A link that is in the library already | Its gist opens. The search stays |
| The connection was lost and is back | The list is read again, so what does not fit any more goes |
| Signing out | The search is deleted from the tab |

A video that finishes or fails is announced also when the search hides it.

## Keyboard and screen readers

- Order of the focus: field, ×, "Filters", what is open there (Watch, Skim, Skip, "Find a tag", the tags), what is chosen, "Clear", the list.
- The whole is a search region with the name "Search your gists". The verdicts are a group named "Verdict", and each button says whether it is on.
  "Filters" says whether they are open. "×" on a tag is "Remove the tag baking", and on a verdict "Remove the verdict Watch".
- Escape in the field empties it, and when it is empty, nothing. Escape in the open filters closes them, and the focus goes to "Filters".
- A removed verdict or tag gives the focus to the next one, or else to "Clear". "Clear" and "Clear the search" give it to the field, because they
  are gone then. On a phone they give it to "Filters", so that the keyboard stays closed over the library that is back.
- One second after the last change the number is said politely, once: "3 gists", or "No gist fits this search."
- The found words are in `<mark>` and in bold.

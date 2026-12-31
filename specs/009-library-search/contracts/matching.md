# Contract: What Fits

The rules of FR-001 to FR-007 in full. They hold for the web interface and for every other client, because only the server decides. Reasons and
numbers are in the [research](../research.md#r3-what-counts-as-the-same-word).

## 1. Preparing a text

The same for what is typed and for what is in a gist:

1. Unicode's compatibility form (NFKD), without accents and without invisible characters
2. Lower case, the same in every language
3. `ß` → `ss`, `æ` → `ae`, `œ` → `oe`, `ø` → `o`, `đ` and `ð` → `d`, `þ` → `th`, `ł` → `l`, `ı` → `i`, `ħ` → `h`, `ŧ` → `t`, `ς` → `σ`
4. Cut at spaces. What is between two spaces is a **chunk**
5. A chunk is cut into **parts** at everything that is not a letter or a digit. `+` and `#` directly after a letter or after each other stay at the end
   of their part
6. A chunk of several parts also has a **joined form**, without the marks

| Text | Parts | Joined |
|---|---|---|
| `B.B.C.` | `b` `b` `c` | `bbc` |
| `Wi-Fi` | `wi` `fi` | `wifi` |
| `1,000` | `1` `000` | `1000` |
| `don't` | `don` `t` | `dont` |
| `C#`, `C++` | `c#`, `c++`, and also `c` | |
| `Crème brûlée` | `creme`, `brulee` | |
| `Smørrebrød` | `smorrebrod` | |
| `Hawaiʻi`, with an apostrophe that Unicode counts as a letter | `hawai` `i` | `hawaii` |

## 2. Typed words

- Each chunk is a word. A chunk without any part is left out. If none is left, there is no search by words.
- Chunks of a single letter that follow each other are one word with marks between them: `b b c` is `b.b.c`. A single digit is not a single letter:
  `5 tips` also finds "50 tips". Neither is a sign of a writing without spaces, because it can be a word of its own: `猫 犬` is two words.
- The same word twice counts once.

## 3. When a word fits exactly

One of these is enough:

| | Rule | Example |
|---|---|---|
| a | A part or a joined form in the gist begins with the joined form of the word | `sour` → "sourdough"; `bbc` → "B.B.C." |
| b | The parts of the word stand in the gist directly after each other, the last one as a beginning | `wi-fi` → "wi fi"; `b.b.c.` → "B B C" |
| c | The word has letters of a writing without spaces, and stands anywhere in the text | `料理` → "日本料理" |

- A single letter with another word after it fits only a whole part, not a beginning. This also holds for the last part of `b b c` in `b b c news`.
- `wi fi` is two words. Both fit "Wi-Fi" by rule a.
- With rule b nothing may lie between the parts, and they are in the same title, tag, key point and so on.

## 4. When a word is similar

- Counted are the least steps from the typed word (its joined form) to a word of the gist: a letter too few, too many or wrong, or two neighbours
  swapped.

| Letters typed | Steps allowed | Compared with |
|---|---|---|
| 1 to 3 | none | |
| 4 | 1 | whole words |
| 5 to 7 | 1 | whole words and their beginnings |
| 8 and more | 2 | whole words and their beginnings |

- A word with `+` or `#`, one with a digit, and one of a writing without spaces have no similar ones.

## 5. When an item fits

- **Searched**: title, channel, tags, TL;DR, key points, their quotes, and what watching adds, except filler. Not the transcript, the owner's notes,
  or the reason of a verdict.
- An item that is not done has only its title and channel.
- **Exact**: every typed word fits exactly, each anywhere in these. **Similar**: every word fits exactly or is similar, and at least one is only
  similar. An item is never both.
- **Verdicts**: its verdict, the owner's or else the current suggestion, is one of the chosen. Without a verdict it does not fit.
- **Tags**: it has all of the chosen. Two tags are the same when they are the same in the library (005 FR-006).
- **Without tags**: it is done and has none.
- Words, verdicts and tags must all fit. Without words everything that fits is exact.

## 6. The line under a row

- Only with words, and only when title and channel do not have all of them.
- **A tag**, if one has all of the words that are missing there. Otherwise **a piece of text**: from the TL;DR, a key point, a quote or what watching
  adds, whichever has most of the missing words, and the first of them in the order of the gist. If no text has any, the tag with most of them.
- The piece begins at a word, at most 20 characters before the first word that fits, and has at most 120 characters. "…" stands where something is left
  out. Nothing else in the text is changed.
- Marked is the whole word in the gist, also when only its beginning or a similar one was typed. In a writing without spaces between words it is what
  was typed, because a "word" there can be a whole sentence.

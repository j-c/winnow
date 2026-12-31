# Feature Specification: Tags on Gists

**Feature Branch**: `005-gist-tags`

**Created**: 2026-12-26

**Status**: Implemented (2026-12-27), not released yet; what was measured, and what is open for the owner, is in
[checklists/validation.md](./checklists/validation.md)

**Input**: User description: "The 'best for' is better served as a series of tags rather than a free text block. This also makes it easier to
search and group later. On the gist page, I want the watch/skim to be just below the title (and creator/time), but above the TL;DR. To the right
of the watch/skip pill, add the tags. Decide what's an appropriate number of tags to show for each layout. While I think it might be worth
allowing the user to add their own tags, let's not worry about that yet. I'm fine with the tags to organically grow over time; we should think of
how to retrospectively apply it to past content. For now, I'll have the LLM decide and assign the tags. For now, do not fully remove the 'best
for', but instead keep it hidden and only show it when the watch section's chevron is expanded. Think through what other UI ramifications this
change brings and surface them to me."

## Clarifications

### Session 2026-12-26

- Q: What do tags describe: the subject, whom the video is for, or both? → A: Only the subject.
- Q: How do gists from before this feature get tags? → A: As part of reprocessing, with a button on the gist. There is no run over the whole
  library. New gists get tags by themselves.
- Q: Do tags appear in the list, or lead to a search? → A: No. In the list they would be too noisy, and leading to a search is not planned.
- Q: In which language are tags, and how are they written? → A: Always in English and in lower case, for now. Other languages come later.
- Q: May gists that are made at the same time get different tags for the same thing? → A: Yes, small inconsistencies are fine for now.

### Session 2026-12-27

- Q: May a tag be the name of the channel? → A: Only when the video is about it. A channel that is named after a program and talks about another one
  does not get its own name as a tag.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - See the verdict and the tags right under the title (Priority: P1)

I open a gist. Directly under the title and the channel I see one line: the verdict, and a few tags. Before reading a sentence I know whether
Winnow thinks it is worth my time and what it is about. The sentence "Best for …" no longer takes space. It is there when I open the line,
together with the reason and the buttons.

**Why this priority**: This is the change that is asked for. It is useful with the first new gist, before any older gist has tags.

**Independent Test**: Submit a new video, open its gist in each of the four layouts, and find the verdict and tags under the title, with "Best
for" only after opening the line.

**Acceptance Scenarios**:

1. **Given** a video that I just submitted, **When** its gist is finished, **Then** it has tags without my doing anything.
2. **Given** a finished gist, **When** I open it, **Then** I see, in this order: title, channel and length, one line with the verdict and the tags
   to its right, on a phone the picture, and then the TL;DR.
3. **Given** a gist with five tags, **When** I open it on a phone, **Then** I see the first three and "+2".
4. **Given** the closed line, **When** I tap anywhere on it, also on a tag, **Then** it opens and shows all tags, "Best for …", the reason and the
   buttons. A second tap closes it.
5. **Given** the open line, **When** I tap Watch, Skim or Skip, **Then** the verdict in the line changes, "Saved" appears, and no tag moves.
6. **Given** a gist with tags, **When** I have its suggestion made again or rate it, **Then** its tags and "Best for" stay as they are.

---

### User Story 2 - The same subject gets the same tag (Priority: P2)

I submit a second video on a subject that I already have a gist about. It gets the tag that the first one has, and not another word for the same
thing. New subjects bring new tags. Nobody has to keep a list.

**Why this priority**: Tags can only be used for searching and grouping later when they repeat. A library with a different tag on every gist would
have to be tagged again.

**Independent Test**: Submit two invented videos on one subject and one on another. The first two share a tag; the third shares none with them.

**Acceptance Scenarios**:

1. **Given** a gist with the tag "sourdough", **When** another video about sourdough is finished, **Then** it has the tag "sourdough", written the
   same way.
2. **Given** a library with tags, **When** a video on a new subject is finished, **Then** it gets new tags, and none that does not fit it.
3. **Given** the tag "high altitude", **When** the model answers "High-Altitude", **Then** the gist gets the tag "high altitude".

---

### User Story 3 - Reprocess a gist (Priority: P2)

I open a gist from before this feature. It has no tags. I press "Reprocess" at its end, and Winnow makes the whole gist again as it would make a new
one, tags included. Until it is ready I go on reading the old one. My rating stays. I can do the same with any gist, for example after changing the
model.

**Why this priority**: It is the way for older gists to get tags. Today, reprocessing means deleting a gist and submitting its video again, which
moves it to the top of the list. It needs the tags of User Story 1 first.

**Independent Test**: Reprocess a rated gist without tags. It gets tags and a new text, and keeps its rating and its place in the list. Then let a
reprocessing fail, and find the old gist untouched.

**Acceptance Scenarios**:

1. **Given** a gist without tags, **When** I open it, **Then** its line shows the verdict alone, without a gap or a note about missing tags.
2. **Given** a finished gist, **When** I press "Reprocess", **Then** I see that it is being made again, and the old gist stays readable.
3. **Given** a gist that is being reprocessed, **When** the new one is ready, **Then** it takes the place of the old one without reloading, with
   tags, "Best for" and a new suggestion.
4. **Given** a gist that I rated and whose video I opened, **When** it has been reprocessed, **Then** my rating and the watched mark are as they
   were, and it stands at the same place in the list.
5. **Given** a gist that is being reprocessed, **When** that fails, **Then** the old gist is still there, whole, with a note that says why and
   a way to try again.
6. **Given** a video that is no longer on YouTube, **When** I reprocess its gist, **Then** it works, because Winnow kept the captions.

### Edge Cases

- A very short video supports only one or two tags: it gets these, and none is added to reach a number.
- The tags cannot be made, or none of them can be used: the gist is finished all the same, with its verdict and without tags.
  Reprocessing tries again. A gist that had tags before it was reprocessed keeps those.
- There is no verdict: the line says so, as today, with the tags to its right.
- A suggestion is being made again or has failed: the message stands directly under the line, as it does in today's block.
- Long tags: the page never scrolls sideways. What does not fit two lines is counted in "+2".
- The gist language is not English: the tags are in English all the same.
- Two gists on one subject are made at the same time: they can get different tags for it, or two spellings of one. That is accepted for now.
- A gist is deleted while it is being reprocessed: it is gone, and nothing of it comes back.
- Winnow restarts while a gist is being reprocessed: it carries on by itself, as with a new submission, and the old gist stays until then.
- "Reprocess" is pressed twice, or while a new suggestion is being made: the gist is made once, and there is one suggestion at the end.
- The video of a gist that is being reprocessed is submitted again: its gist opens, as today.
- The new gist is ready while I read the old one: it is replaced, and what I have unfolded stays unfolded.
- A rated gist is deleted and its rating is kept: its tags are deleted. When the video is submitted again, its new gist gets new ones.
- A video that is not finished, or that failed: no tags and no line, as there is no verdict today.

## Requirements *(mandatory)*

### Functional Requirements

**The tags**

- **FR-001**: Every new gist MUST get 3 to 5 tags, from the particular to the general: first what the video is about, and last the wider field that
  it belongs to ("sourdough" … "baking"). It MUST get fewer when the gist does not support three.
- **FR-002**: A tag MUST name a subject: something that the video is about. It MUST NOT say whom the video is for, how much one has to know, or what
  sort of video it is ("beginners", "tutorial").
- **FR-003**: A tag MUST have one to three words and at most 30 characters, in English and in lower case, names and abbreviations included. A gist
  MUST NOT have the same tag twice.
- **FR-004**: Tags MUST be made only from the gist and the details of its video. They MUST NOT name anything that these do not say, apart from the
  wider field of their subject. They MUST NOT depend on the taste description or on any rating, and MUST NOT repeat the verdict, the length, or
  that it is a video. The name of the channel MUST be a tag only when it is a subject of the gist, and never because the channel made the video.
- **FR-005**: Winnow MUST decide and assign the tags by itself. There MUST NOT be a fixed list; a new tag can come with any gist.
- **FR-006**: When a tag that the library already has fits the gist, Winnow MUST use it instead of a new one with the same meaning. It MUST NOT use a
  tag only because the library has it. Tags that differ only in spaces or hyphens MUST be one tag, written as in the library. Gists that are made at
  the same time do not have to know each other's tags.
- **FR-007**: A tag that no gist has any more MUST be forgotten.
- **FR-008**: When the tags cannot be made, or not within 30 seconds, the item MUST still be finished, with its whole gist and its verdict.
  Reprocessing it tries again (FR-019).
- **FR-009**: Making a suggestion again, and rating, MUST NOT change the tags. The step that makes the verdict MUST NOT be given them. It keeps
  reading whom the video is for, as before (003 FR-014).
- **FR-010**: Deleting a gist MUST delete its tags, also when its rating is kept.

**On the gist**

- **FR-011**: The verdict MUST stand directly under the title, channel and length, and above everything else: on a phone above the picture, and in
  every layout above the TL;DR. This replaces the place that 001 FR-012b and 004 FR-017 give it. It is still presented as a suggestion.
- **FR-012**: The tags MUST stand to the right of the verdict and of "Close call", in the same line. While it is closed, it MUST show at most this
  many, and MUST take at most two lines of text. One tag is always shown, and is cut off when it alone is wider than the line:

  | Layout | Tags shown | Why |
  |---|---|---|
  | Phone | 3 | With usual tags, three need the same two lines as two |
  | Tablet | 3 | The gist column is as narrow as a phone at its smallest |
  | Laptop and desktop | 4 | One line from about 1440 px, two at 1280 px |
  | 21:9 | 5 | All of them fit one line |

- **FR-013**: Tags that are not shown MUST be counted at the end ("+2"). When the line is open, all tags MUST be shown.
- **FR-014**: "Best for …" MUST be shown only when the line is open, together with the reason. Every new gist MUST still get one.
- **FR-015**: A tag MUST look different from a verdict, not only by its colour. It has no function of its own yet and MUST NOT look like a button;
  a tap on it does what a tap on the line does.
- **FR-016**: "Saving…" and "Saved" MUST NOT move the tags or change the height of the line.
- **FR-017**: A gist without tags MUST show the verdict alone, without a placeholder. Tags that arrive while a gist is open MUST appear without
  reloading and follow 004 FR-024.
- **FR-018**: Screen readers MUST be told the verdict first, then the tags as a list with a name, and how many more there are. The list of gists, the
  strip of pictures, the ratings and the check MUST stay as they are, without tags.
  *Since [spec 009](../009-library-search/spec.md) the list can be filtered by tag. During a search a row can name the tag that it was found by.*

**Reprocessing**

- **FR-019**: Every finished gist MUST have a "Reprocess" button at its end, beside "Delete". It MUST make the whole gist again by the rules for a new
  one: TL;DR, key points, what watching adds, "Best for", tags and suggestion, with the model, language and taste description of today. This
  replaces the assumption of 001 that deleting and submitting again is the way to do it. "Suggest again" stays and makes only the suggestion.
- **FR-020**: It MUST use the captions and the details of the video that Winnow stored with the gist, without fetching anything again.
- **FR-021**: The rating, with its reasons and the suggestion that it answered, the watched mark, and the place in the list MUST stay as they are.
- **FR-022**: The old gist MUST stay whole and readable until the new one is ready, and MUST then be replaced at once and completely. When
  reprocessing fails, it MUST stay, with a note that says why and a way to try again. Without a new suggestion, reprocessing has failed. When only
  the tags cannot be made, the new gist MUST keep the tags of the old one.
- **FR-022a**: Reprocessing MUST run in the background, after new submissions that are waiting, and MUST go on after a restart. Its state MUST be
  visible on the gist without reloading. In the list the gist looks finished, as before.
- **FR-022b**: Winnow MUST NOT reprocess a gist unasked, also not one without tags.

**Access and data**

- **FR-023**: Everything in this feature MUST also be possible through the HTTP API, with the same rules and the same authentication as the web UI.
- **FR-024**: Tags MUST be kept so that a later feature can find and count all gists with a tag, without making any tags again.
- **FR-025**: Winnow MUST NOT write tags to its log. They MUST be sent only to the model provider that the deployer configured, and only for making
  tags. The documentation MUST say that tags of other gists are sent along, since together they show what the owner is interested in.
- **FR-026**: Everything in this feature MUST be usable on a screen 360 CSS pixels wide without horizontal scrolling.
- **FR-027**: Tags in the repository, the image, tests, evaluation samples and pictures MUST be invented or belong to the public evaluation samples,
  and never come from a real person's copy.

### Key Entities

- **Tag**: One to three words that are the same wherever they are used. Exists as long as at least one gist has it.
- **Gist** (from 001 and 003): Now with up to five tags in a fixed order, from the particular to the general. "Best for" stays part of it.
- **Reprocessing**: Making a finished gist again from what is stored. It is waiting, running or failed, at most once at a time for each gist.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: On a phone of 360 × 640 px, the verdict and the tags of a gist whose title takes up to three lines are visible without scrolling.
- **SC-002**: At 360, 768, 1280, 1440 and 2560 px, 100% of closed lines take at most two lines of text, also with "Close call" and five tags of 30
  characters.
- **SC-003**: Over 5 runs of each evaluation sample, at least 95% of the gists get 3 to 5 tags that follow FR-003 and FR-004.
- **SC-004**: Every pair of evaluation samples is run 10 times. Counted over all runs of all pairs on the same subject, the second one gets at least
  one tag of the first in at least 90%. Over all runs of all pairs on unrelated subjects, it gets none in at least 90%.
- **SC-005**: A person who reads the evaluation gists finds no tag for something that the gist does not say, apart from the wider field of its subject.
- **SC-006**: In 100% of reprocessed gists, the rating, the watched mark and the place in the list are what they were. In 100% of reprocessings
  that fail or are interrupted, the TL;DR, key points, "Best for", tags and suggestion of the old gist are identical to what they were.
- **SC-007**: A captioned video up to 60 minutes long still has its gist, now with tags, within 3 minutes of submission (001 SC-001), and a
  reprocessed one within 3 minutes of the tap when nothing else is waiting. What the verdict step is given is identical with and without tags.

## Assumptions

- **"Best for" stays in use.** It is hidden, not retired: the verdict step reads it, so leaving it out would change verdicts. Whether to remove it
  is decided later, together with a check of the verdicts.
- **3 to 5 tags.** Fewer do not group well, and more do not fit and tell less. The numbers for the layouts were measured on the widths of today's
  gist column, with invented tags of 10 to 20 characters.
- **On a phone the line stands above the picture.** That is "just below the title and creator", as asked. The picture moves down by one or two lines.
- **Reprocessing makes the whole gist again**, not only its tags. That is what the word means since 001, one button does not have to explain what it
  leaves out, and an older gist gets everything that was improved since. Its text will therefore read differently afterwards.
- **No question before reprocessing.** Unlike deleting, it removes nothing that the owner made. The old text cannot be brought back.
- **To revisit later: "Suggest again" beside "Reprocess".** Both stay for now (FR-019), although the second does all that the first does. Once
  reprocessing has been in use for a while, the owner decides whether two buttons are still needed, or whether one can go or be named better.
- **The stored captions are used as they are.** Whoever wants better captions that YouTube got later deletes the gist and submits the video again.
- **Older gists have no tags until they are reprocessed one by one.** That is accepted. A later feature that groups by tag has to deal with it.
- **Out of scope**, for later specs: tags in other languages than English; own tags; changing, removing, renaming or joining tags; searching,
  filtering and grouping by them; tags in the list of gists; reprocessing many gists at once; earlier versions of a gist; removing "Best for"; tags as
  an input for verdicts.
- **Wrong tags stay for now.** Without a way to change tags, a tag that does not fit goes only with its gist or when that is
  reprocessed. Near duplicates ("ai" and "artificial intelligence") are rare because of FR-006, but not impossible; joining them belongs to the
  spec for own tags.
- **When tags get a function later**, for example to show all gists with the same tag, each needs an area of 44 × 44 px and a tap of its own. The
  line can then no longer open as a whole, only with its chevron.
- **Taste export**: it holds ratings and what verdicts are made from. Tags are not part of that and are not added. They stay readable through the
  HTTP API and exportable in an open format (constitution, Principle VI).
- **The specs before this one** (001 FR-012b and its assumption about reprocessing, 004 User Story 1, FR-017 and FR-019, and its interface
  contract) get a note about what changes when this is built.

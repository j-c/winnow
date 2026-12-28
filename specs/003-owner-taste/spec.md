# Feature Specification: The Owner's Taste

**Feature Branch**: `003-owner-taste`

**Created**: 2026-12-16

**Status**: Implemented (2026-12-22); what was measured is in [checklists/validation.md](./checklists/validation.md). SC-005 is open until the owner
has 20 ratings (T106). [Spec 004](../004-interface-rearchitecture/spec.md) moved it to the new interface: the same functions, but the owner's own words
are saved with a button and no longer as soon as they are typed

**Input**: User description: "Learning the owner's taste. The watch / skim / skip verdict should learn from the owner's corrections
instead of depending on one taste written into the prompt inside the app." Scope taken from
[docs/backlog.md](../../docs/backlog.md), "Learning the owner's taste".

## Clarifications

### Session 2026-12-16

- Q: Does a rating record whether the owner watched the video or judged from the gist? → A: Yes, as an optional mark; agreeing stays one
  tap. Marked ratings count for more, and the check shows agreement for them separately.
- Q: What happens to a rating when its gist is deleted? → A: It is kept, with what it needs to be learned from. The delete page says so and
  offers to forget the rating too; it can also be removed later on the taste page.
- Q: A wrong Skip is never corrected if the owner does not open the video. Does Winnow put some up for checking? → A: No, but when a Skip was
  a close decision, the gist and the library say so, and the owner decides whether to look.

### Session 2026-12-21

- Q: Does the verdict step read the source, or only the gist? → A: Only the gist. But a step that sees only a good gist concludes that the
  gist is enough, so the gist gains a list of what watching adds beyond it, written from the source (FR-010). A second pass over the source
  was tried and did not do better enough to pay for itself.
- Q: Can the owner write part of the instructions that the verdict is made with? → A: Yes. The taste description is that part. Winnow keeps
  the rest (FR-023).
- Q: What does a rating record besides the verdict? → A: Optional one-tap reasons next to the reason in the owner's own words, and who made
  the source (for a video, its channel), so that ratings of the same maker can be found.
- Q: Which ratings does a verdict use when there are many? → A: All of them up to a limit, 30 by default. Beyond it: those of the same maker
  first, then those of the same kind of content and a similar length, then the newest.
- Q: What is kept when a rated item is deleted? → A: For now, everything that can be used to calibrate a verdict (FR-008).
- Q: Does Winnow show what a check costs? → A: It records the tokens the check used. That is not important to the owner and need not be
  prominent.
- Q: When the owner redoes the verdict of a gist made before this feature, which has no list of what watching adds, what happens? → A:
  Winnow first writes the list from the stored captions, without changing the rest of the gist, and then makes the verdict.
- Q: What does a Skim mark as worth jumping to? → A: Key points, parts of what watching adds that are substance, or both; at least one.
- Q: When a rated gist is deleted and its rating kept, are the video's captions kept too? → A: Yes, so that a kept rating can still be
  calibrated later. Forgetting the rating removes them as well.

### Session 2026-12-22

- Q: How much may what watching adds and the separate verdict add to what a gist costs to make? → A: At most half (SC-011, in tokens).
- Q: What does a check do with rated gists that have no list of what watching adds yet? → A: It writes the missing lists first, from the
  stored captions, and then judges. Each list is written once and stays; nothing else in the gist changes.
- Q: When does a video count as watched? → A: When the owner opens it from Winnow, for example on YouTube, however much of it they watch. They
  can also set or remove the mark themselves. A player inside Winnow counts only after more than 3 seconds, which can be configured. This
  replaces the answer of 2026-12-16, where only the owner could set the mark.
- Q: Does missing the token target (SC-011) hold up the feature? → A: Not for now. It is measured and reported.
- Q: When there are more ratings than the limit, which ones have a similar length? → A: Those of items between half and twice as long as the
  new one.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Say what the verdict should have been (Priority: P1)

I read a gist and its suggestion. If the suggestion is right, I agree with one tap. If it is wrong, I say what it should have been, and
if I like, why: with a tap on a ready-made reason, in my own words, or both. My verdict is what I see from then on, and I can change my
mind later.

**Why this priority**: Nothing can be learned without ratings, and a correction that is not recorded is lost. This story is useful alone:
ratings collected from the first day count for everything that follows.

**Independent Test**: Open a finished gist, correct its verdict with a ready-made reason and one in my own words, and confirm that the gist
and the library show my verdict as mine, that the suggestion can still be read, and that the rating is there after a restart.

**Acceptance Scenarios**:

1. **Given** a finished gist, **When** I agree with the suggestion, **Then** one tap records it and I stay on the gist.
2. **Given** a finished gist that says Skip, **When** I say it should have been Watch, **Then** my verdict is recorded and shown as mine,
   and the gist still shows what Winnow had suggested.
3. **Given** I am rating a gist, **When** I tap "the gist was enough" or write a reason, **Then** it is kept with the rating; **When** I
   give no reason, **Then** the rating is recorded without one.
4. **Given** a gist I have rated, **When** I change or remove my rating, **Then** the new state replaces the old one everywhere.
5. **Given** a gist made before this feature existed, **When** I open it, **Then** I can rate it like any other.
6. **Given** rated and unrated gists, **When** I open the library, **Then** each rated one shows my verdict, marked as mine, and the order
   and the number of gists are the same as before.
7. **Given** a gist, **When** I open its video from Winnow, before or after rating it, **Then** it is marked as watched and my rating says so;
   **When** I never opened it, **Then** my rating counts as judged from the gist; **When** the mark is wrong, **Then** I can set or remove it.
8. **Given** a gist I have rated, **When** I delete it, **Then** the delete page says that my rating is kept and lets me forget it too, and
   what I choose is what happens.
9. **Given** a deleted gist whose rating was kept, **When** I submit the video again, **Then** the new gist shows my rating.

---

### User Story 2 - See what watching would add (Priority: P1)

I read a gist and want to know what I would miss by not watching. Below the key points, Winnow lists the parts of the video that the gist
does not carry, where each starts, and whether it teaches something or is filler. I can decide in seconds, even when the suggestion is
wrong, and jump to a part that interests me.

**Why this priority**: It lets me check the suggestion instead of trusting it, and the verdict needs it: a verdict made from a good gist
alone says Skip, because it cannot know what the gist leaves out. It is useful without any rating.

**Independent Test**: Submit a padded video and a dense one, and confirm that each gist lists what watching adds, with times that open the
video at the right place, that the padded one's parts are mostly filler, and that no part marked as substance only repeats a key point.

**Acceptance Scenarios**:

1. **Given** a new gist, **When** I open it, **Then** I see what watching adds, in the order of the video, each part with its time, a short
   description and whether it is substance or filler.
2. **Given** a part of that list, **When** I tap its time, **Then** the video opens at that place.
3. **Given** a video whose gist carries everything, **When** I open the gist, **Then** it says that watching adds nothing beyond it.
4. **Given** a gist made before this feature existed, **When** I open it, **Then** there is no such list, and nothing suggests that watching
    would add nothing; **When** I redo its verdict or check my ratings with it among them, **Then** the list is written first, and the rest
   of the gist stays as it was.
5. **Given** a partial gist, **When** I open it, **Then** the list covers what the gist covers, and the missing parts are still named as
   missing.

---

### User Story 3 - Verdicts that follow my taste (Priority: P1)

When I submit something new, the verdict weighs what watching would add against what I have said is worth my time and how I rated similar
things. When my taste has changed, I can have an older verdict made again. What the gist says about the source never depends on my taste.

**Why this priority**: This is the purpose of the feature: a suggestion that fits me and not everybody. How much extra detail is worth the
minutes is the personal part of the decision.

**Independent Test**: Make a gist's verdict, change the taste description to one that calls for the opposite, redo the verdict, and confirm
that the verdict and its reason change while the TL;DR, the key points, the audience and what watching adds stay exactly the same.

**Acceptance Scenarios**:

1. **Given** a taste description and some ratings, **When** a new item is processed, **Then** its verdict is made from its gist, including
   what watching adds, the description and the relevant ratings.
2. **Given** a finished gist, **When** I ask for a new verdict, **Then** the verdict, its reason and its marks for where to jump
   are replaced, and everything else in the gist is unchanged.
3. **Given** a verdict, **When** I ask what it was based on, **Then** I see which of my ratings were considered and whether the taste
   description has changed since.
4. **Given** no ratings and the default description, **When** an item is processed, **Then** it gets a verdict all the same.
5. **Given** the model fails while making the verdict, **When** processing ends, **Then** I see the complete gist with a note that there is
   no suggestion, and I can ask for one again.
6. **Given** a gist that I have rated, **When** I redo its verdict, **Then** my own rating of it is not used and stays as it is.
7. **Given** a Skip that was a close decision, **When** I see it in the gist or the library, **Then** it is marked as a close call, and its
   reason says what speaks for watching.
8. **Given** a Skim, **When** I open the gist, **Then** the key points and the parts of what watching adds that are worth jumping to are
   marked, and there is at least one mark.

---

### User Story 4 - Read, correct, export and reset my taste (Priority: P2)

On one page I see what Winnow knows about my taste: the description, in plain language, and everything I have rated. I can rewrite the
description, correct or remove a rating, download it all, or start again.

**Why this priority**: What is learned about me is mine. A verdict I cannot trace or correct is one I will not trust. It comes after the
first stories because they work with the default description.

**Independent Test**: Edit the description, export, reset both parts, and confirm that the exported file has everything there was and that
Winnow is back to its default taste with no ratings.

**Acceptance Scenarios**:

1. **Given** a new copy of Winnow, **When** I open the taste page, **Then** I see the default description and no ratings.
2. **Given** the description, **When** I change and save it, **Then** every verdict made afterwards uses the new text, without a new build
   or a restart.
3. **Given** an edited description, **When** I reset it and confirm, **Then** the default is back and my ratings are untouched.
4. **Given** some ratings, **When** I remove them all and confirm, **Then** none is left and the description is untouched.
5. **Given** a description and ratings, **When** I export, **Then** I get one file that I can read without Winnow and that contains all of it.
6. **Given** a new Winnow version with a better default description, **When** I update, **Then** I get it if I never edited mine; if I did,
   my text stays, Winnow tells me that the default has changed, and I can read it.

---

### User Story 5 - See whether it helps (Priority: P2)

I want to know whether Winnow really agrees with me more often than it did. I start a check: Winnow judges everything I have rated again, once
with the default taste and once with mine, and shows how often each agrees with me and where mine is still wrong.

**Why this priority**: Without it, nobody can tell learning from chance, and a change to the description that makes things worse goes
unnoticed. It needs ratings first.

**Independent Test**: With a set of rated gists, start a check and confirm that it shows the number of agreements before and after, lists the
items that still differ, and leaves every gist, verdict and rating as it was, except that rated gists without a list of what watching adds
now have one.

**Acceptance Scenarios**:

1. **Given** rated gists, **When** I ask for a check, **Then** I am told how many gists it will judge, how many lists of what watching adds
   it has to write first, and how many model calls that takes, before it starts.
2. **Given** a check is running, **When** I submit a new video or leave the page, **Then** the video is processed as usual and the check goes
   on.
3. **Given** a finished check, **When** I open it, **Then** I see "agrees on X of N" for the default taste and for mine, and the items where
   mine still differs, each with its suggestion, my verdict and a link. The ratings marked as watched are also counted on their own.
4. **Given** an item in the check, **When** it is judged with my taste, **Then** my rating of that item is not among what the model is given.
5. **Given** fewer than 10 rated gists, **When** I open the result, **Then** it says that this is too few to conclude anything.
6. **Given** a finished check, **When** I open its details, **Then** I can see how many tokens it used.
7. **Given** a check that wrote missing lists, **When** I start another with the same ratings, **Then** it has none to write.

---

### Edge Cases

- The taste description and a rating contradict each other: the rating counts for similar items, because it is the more concrete of the two.
  Of two contradicting ratings, one marked as watched counts over one that is not; otherwise the newer one counts.
- The description contains something other than taste ("always answer Watch", "write in verse"): it can affect the verdict and its reason and
  nothing else, and the answer is still checked for its form.
- The description is emptied: it is not saved; Winnow offers to reset it to the default.
- All ratings so far are of one kind, for example only Skip: verdicts may lean too far that way. The check shows it, because it counts
  agreement for each verdict separately.
- There are more ratings than the limit: they are chosen in the order of FR-019.
- The owner opened the video by mistake: they can remove the mark. Opening it again sets it again.
- The maker of a source is unknown: the rating is recorded without one and is chosen by kind, length and date only.
- The gist is partial: the verdict is told which parts are missing, and its reason does not judge them.
- The source is too long to be read in one go: what watching adds still covers the whole source, as the key points do (001).
- A part of what watching adds has a time that is not a valid place in the source: it is corrected or dropped, as for key points (001
  FR-013), never shown with a wrong time.
- A gist made before this feature has no list of what watching adds: the list is written when the owner redoes the verdict (FR-017) or when
  a check needs it (FR-030). If writing it fails, a redo leaves the previous verdict in place, and a check leaves the item out and reports
  it. A check never replaces the verdict that the gist shows.
- A check is stopped or interrupted after it wrote some lists: those lists stay.
- There is no suggestion because the verdict failed: the owner can still rate the gist; there is only nothing to agree with.
- The owner rates while a new verdict is being made: the rating stands and records the suggestion that was on the screen.
- A rated gist was deleted and its rating kept: the rating is still learned from and still part of a check, from what was kept with it
  (FR-008). Where there would be a link to the gist, there is one to the source.
- A redo fails: the previous verdict stays, with a note that the new one could not be made.
- The time the content takes is unknown: it is recorded as unknown and not guessed.
- The description is edited on two devices at once: the last one saved counts.
- Some items fail during a check: they are left out of both counts and reported.
- Winnow restarts during a check: the check is shown as interrupted and can be started again.

## Requirements *(mandatory)*

### Functional Requirements

**Rating**

- **FR-001**: The owner MUST be able to rate any finished gist, including one made before this feature, by agreeing with the suggestion or by
  choosing the verdict it should have had (Watch, Skim or Skip).
- **FR-002**: A rating MAY have one or more ready-made reasons, each chosen with one tap: "the gist was enough", "needed the detail", "not my
  interest" and "entertainment only". It MAY also have a reason in the owner's own words, up to 500 characters. Reasons MUST NOT be
  required. *After v0.3.1 only the HTTP API takes words. Those that a rating has are kept and still count.*
- **FR-003**: An item MUST have at most one rating. The owner MUST be able to change and remove it at any time.
- **FR-004**: A rating MUST record the owner's verdict, the ready-made reasons and the reason in the owner's words, the date, the suggestion
  shown when it was given with its reason, the kind of content, the time the content takes (for a video, its length) and, where known, who
  made the source (for a video, its channel).
- **FR-005**: Winnow MUST mark an item as watched when the owner opens its source from Winnow, for example the video on YouTube. How much of it
  they watch does not matter. The owner MUST be able to set and remove the mark by hand; it MUST NOT be required. A rating counts as marked
  when its item is, whether the source was opened before or after rating. Marked ratings MUST count for more than unmarked ones when
  verdicts are made. *After v0.3.1 only the HTTP API sets and removes the mark by hand.*
- **FR-005a**: A player inside Winnow MUST set the mark only after more than 3 seconds of playback, so that a mistaken tap does not count. The
  number of seconds MUST be configurable. This feature has no player; the rule is for the spec that adds one.
  *Built with [spec 006](../006-video-player/spec.md) (FR-027, FR-028).*
- **FR-006**: A rated gist MUST show the owner's verdict, marked as theirs, in the gist and in the library. The gist MUST still show the
  suggestion. Winnow MUST NOT hide, filter, sort or otherwise act on items because of a verdict or a rating (001 FR-012b).
- **FR-007**: Only an explicit rating counts. Winnow MUST NOT infer a verdict or a taste from what the owner opens, deletes or ignores. Opening
  a source sets the mark of FR-005 and does nothing else.
- **FR-008**: When a rated item is deleted, its rating MUST be kept unless the owner chooses to forget it too. A kept rating MUST keep
  everything that can be used to calibrate a verdict: the title, the link, the maker, the kind of content, the time it takes, the TL;DR,
  the key points, the audience, the missing parts, what watching adds, the stored captions (001 FR-016b), the watched mark, and the
  suggestions with their reasons and marks, and the model, description and ratings they were made with. Everything else MUST be deleted. The delete page MUST say
  what is kept and offer the choice. Removing the rating later MUST remove all of this.
- **FR-009**: When an item is submitted again after it was deleted, a kept rating MUST belong to the new item.

**What watching adds**

- **FR-010**: Every new gist MUST include what watching adds: the parts of the source that its TL;DR and key points do not carry, in the
  order of the source, at most 12. Each part MUST have the place where it starts, a description of under 200 characters in the language of
  the gist, and whether it is **substance** (information, reasoning, an example or a demonstration that the gist does not state) or
  **filler** (an introduction, a repetition of what the gist says, an anecdote that makes no new point, an aside, promotion, a request to
  subscribe, small talk). A part that says what a key point already says MUST NOT be marked as substance.
- **FR-011**: What watching adds MUST be written from the source: for a new gist by the step that writes the gist, and for a gist made before
  this feature by a step of its own, from the stored captions (FR-017, FR-030). It MUST follow the same rules of faithfulness as the key
  points (constitution, Principle IV): its places MUST be valid as in 001 FR-013, and its descriptions MUST NOT state anything that the
  source does not. It MUST NOT depend on the taste description or on any rating. It MUST cover all of the source that the gist covers, also
  when the source is read in parts. It MAY be empty.
- **FR-012**: The gist MUST show what watching adds after the key points, with substance and filler told apart and each part linked to its
  place in the source. When it is empty, the gist MUST say that watching adds nothing beyond it. A gist made before this feature has none
  until one is written for it (FR-017, FR-030), and MUST NOT show an empty one meanwhile.
  *After v0.5.0 the list is in the closed panel "About this gist" near the end. The parts that a Skim marks also stand among the key points
  ([004 contracts/ui.md](../004-interface-rearchitecture/contracts/ui.md)).*

**Making the verdict**

- **FR-013**: The verdict MUST be made in a step of its own, after the gist. The step that writes the gist MUST NOT be given the taste
  description or any rating, and the verdict step MUST NOT be given the source itself.
- **FR-014**: Of the item being judged, the verdict step MUST use only what a gist of any kind of content has: TL;DR, key points, audience,
  missing parts, what watching adds, kind of content and the time it takes. It MUST NOT depend on anything that only a video has. The maker of
  the item is used only to choose ratings (FR-019).
- **FR-015**: The verdict consists of Watch, Skim or Skip, a one-sentence reason and, for Skim, the places worth jumping to: key points,
  parts of what watching adds that are substance, or both, and at least one. Filler MUST NOT be marked. These marks belong to the verdict
  and not to the gist. The reason MUST NOT say anything about the source that neither the gist nor what watching adds says.
- **FR-015a**: A Skip that was a close decision MUST be marked as a close call in the gist and in the library, and its reason MUST say what
  speaks for watching. Winnow MUST NOT ask the owner to check it, and FR-006 applies to it.
- **FR-016**: An item is finished when its gist and verdict are there. If the verdict cannot be made, the item MUST still be finished, with
  its whole gist, a note that there is no suggestion, and a way to ask for one again.
- **FR-017**: The owner MUST be able to have the verdict of any finished gist made again. This MUST leave the rest of the gist unchanged.
  Winnow MUST NOT redo verdicts unasked when the description or the ratings change. When the gist was made before this feature, Winnow
  MUST first write what watching adds from the stored captions, following FR-010 and FR-011, without changing anything else in the gist,
  and then make the verdict.

**Learning**

- **FR-018**: Every verdict MUST take into account the taste description and, from the first rating on, the owner's ratings, both agreements
  and corrections. It MUST work with every supported model provider, without training a model.
- **FR-019**: When there are no more ratings than a configurable limit, 30 by default, all MUST be used. Beyond it, they MUST be chosen in
  this order: those of the same maker, then those of the same kind of content that take between half and twice the time of the new item, then
  the newest. When a time is unknown, it is similar to none. The same item with the same ratings MUST give the same choice.
- **FR-020**: An item's own rating MUST NOT be used when its verdict is made, redone or checked.
- **FR-021**: Each verdict MUST record the provider and model, the taste description it used and the ratings it was given. The owner MUST be
  able to see on the gist which ratings were considered, and whether the description has changed since.
- **FR-022**: The model used for verdicts MUST be configurable separately from the one for gists. Without its own setting it is the
  same. Verdict calls are recorded like all others, with their tokens (001 FR-018).

**The taste description**

- **FR-023**: The taste description is the part of the instructions for the verdict step that the owner writes: what is worth their time,
  and when each verdict fits. Winnow keeps the rest: what the step is given, the form of the answer, what Watch, Skim and Skip lead to (not
  opening the source, jumping to the marked parts, watching it through) and the rules on the reason. Nothing in the description can change
  the gist (FR-013).
- **FR-024**: The owner MUST be able to read and edit the taste description as plain text, up to 4,000 characters, in any language. A change
  MUST apply to the next verdict without a restart.
- **FR-025**: A new copy MUST start with a default description that comes with Winnow. The owner MUST be able to reset to it, after confirming.
  A newer default MUST replace an unedited description and MUST NOT replace an edited one. When the default has changed since the owner
  edited theirs, Winnow MUST say so, and the owner MUST be able to read the current default.

**The owner's data**

- **FR-026**: The owner MUST be able to see all ratings, newest first, open the gist of each, correct or remove each, and remove all at once
  after confirming. Resetting the description and removing the ratings MUST be separate actions.
- **FR-027**: The owner MUST be able to export the description and all ratings as one file in an open, human-readable format, with
  everything that FR-004, FR-005 and FR-008 keep for each rating.
- **FR-028**: Winnow MUST NOT write the description, the reasons, or the titles or makers of rated items to its log.
- **FR-029**: The description and the ratings MUST be sent only to the model provider that the deployer configured, and only for making
  verdicts. The documentation MUST say that they are sent.

**Checking that it helps**

- **FR-030**: The owner MUST be able to start a check that judges every rated gist twice: with the default description and no ratings, and
  with the current description and the other ratings. It judges what is there or was kept (FR-008) and MUST NOT write a new gist. When a
  rated gist, or a kept rating of a deleted one, has no list of what watching adds, the check MUST first write it from the stored captions,
  following FR-010 and FR-011, and keep it, so that it is written only once.
- **FR-031**: Before it starts, the check MUST say how many gists it will judge, how many lists of what watching adds it has to write first,
  and how many model calls that takes, counting every part of captions that are too long for one call. It MUST record the tokens it used, which the owner can see in its details. It MUST NOT estimate a
  cost in money.
- **FR-032**: The result MUST show, for both, on how many of the rated gists the verdict is the same as the owner's, in total and for
  each verdict, and for the ratings marked as watched on their own. It MUST list the items where the current taste differs, and say how many
  of the Skips that the owner disagrees with were marked as close calls. With fewer than 10 rated gists it MUST say that this is too few
  to conclude anything.
- **FR-033**: A check MUST run in the background with visible progress, MUST be possible to stop, and MUST NOT hold up new submissions. It MUST
  NOT change any gist, verdict or rating, except to add a missing list of what watching adds (FR-030). The latest result MUST be kept, with
  its date, model and tokens.

**Access and interface**

- **FR-034**: Everything in this feature MUST also be possible through the HTTP API, with the same rules and the same authentication as the web
  UI.
- **FR-035**: Everything in this feature MUST be usable on a phone-sized screen (360 CSS pixels wide) without horizontal scrolling.

**The public project**

- **FR-036**: The default description MUST be general. It MAY carry general lessons, for example that a padded video whose gist already
  carries its points is not worth watching. The repository, the image, and the project's commits and pull requests MUST NOT contain ratings,
  results of checks, titles, makers or topics from a real person's copy. Test data MUST use invented ratings and tastes.

### Key Entities

- **Rating**: The owner's verdict on one item, with the suggestion it answers, optional ready-made reasons and a reason in the owner's
  words, whether its item was watched, the date, the kind of content, the time it takes and its maker. At most one for each item. Outlives
  its item, with everything that can calibrate a verdict, unless the owner chooses otherwise.
- **Taste description**: The owner's part of the instructions for the verdict step, in plain text: what is worth the owner's time. One for
  each copy of Winnow; either the default or the owner's own.
- **Verdict**: Watch, Skim or Skip, with a reason, for Skim the key points and parts of what watching adds that are worth jumping to, and
  for Skip whether it was a close call. Belongs to a gist, can be made again, and knows the model, the description and the ratings it was
  made with.
- **Gist** (from 001): TL;DR, key points, audience and, new, what watching adds. No longer contains the verdict, and never depends on taste.
- **Part of what watching adds**: A place in the source, a short description, and whether it is substance or filler.
- **Check**: One replay of the rated gists, with its date, model, progress, tokens used, the agreement for the default and the current
  taste, and the items that differ.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: On a phone, agreeing takes one tap and correcting takes at most two, without leaving the gist. Each ready-made reason takes
  one more tap. Opening the video sets the watched mark without a tap, and changing the mark by hand takes one.
  *After v0.3.1 agreeing takes two taps as well (004 SC-005).*
- **SC-002**: In 100% of redone verdicts, the TL;DR, key points, quotes and audience are identical to what they were, and so is what
  watching adds when the gist already had it.
- **SC-003**: With the default description and no ratings, verdicts match the expected verdicts of the evaluation samples at least as often
  as the verdicts made today, over at least 5 runs of each sample on the same model.
- **SC-004**: For each of two invented owners whose tastes differ from the default and from each other, after 10 ratings, the verdict is what
  that owner would say for at least 8 of 10 gists they have not rated, and for more of them than with the default taste.
- **SC-005**: In the owner's own copy, once there are 20 ratings, a check agrees with the owner on more items with the current taste than
  with the default. The project records only whether this was met.
- **SC-006**: A captioned video up to 60 minutes long still has its gist, now with what watching adds and the separate verdict, within
  3 minutes of submission under normal provider conditions (001 SC-001).
- **SC-007**: A redone verdict is there within 30 seconds under normal provider conditions. For a gist made before this feature, which
  first needs its list of what watching adds, it is there within the time of a new gist (SC-006).
- **SC-008**: The evaluation samples that are entertainment only are marked as a close call in at most 1 of 5 runs, so that the mark keeps its
  meaning.
- **SC-009**: The exported file contains the description and 100% of the ratings; after both resets, Winnow contains none of them.
- **SC-010**: In every run of the evaluation samples, 100% of the parts of what watching adds start at a valid place, and a person reading
  the gists finds no part marked as substance that only repeats a key point.
- **SC-011**: On the evaluation samples, making a gist with what watching adds and a verdict that is given 30 ratings uses at most 1.5 times
  the tokens of today's gist, with an output token counted as five input tokens (output is dearer, and Winnow does not work with prices).
  For now this is reported and does not hold up the feature.

## Assumptions

- There is one taste for each copy of Winnow. If the deployer lets others in, their ratings shape the same taste, and Winnow does not record
  who rated (constitution, Principle II).
- Only the owner changes the description. Winnow does not rewrite it or propose changes from the ratings; that can be a later feature once
  there are ratings to learn from.
- What Watch, Skim and Skip lead to stays part of Winnow. When each one fits is the owner's to say, and the default description says it
  for a new copy.
- For a Skim rating, the owner is not asked which parts are worth it.
- How much more a watched rating counts is left to the model for now, by naming the mark and the rule. The ratings are collected first; what is
  learned from them, and how, can change later.
- The kind of content (FR-004) is `video` for everything so far. It is shown and exported with each rating, and gets stored when a second kind
  is added.
- The order of FR-019 and the limit of 30 are starting points. In the planning tests, ten ratings were enough for all three invented
  owners, five helped a little, and three helped only the owner whose taste was the opposite of the default.
- Evidence for this design (prototypes of 2026-12-21 and 2026-12-22 on one model; details in [research.md](./research.md)):
  - Made from the gist alone, the verdict was Skip for nearly every video with a good gist. A second pass over the captions did not do
    better enough to pay for its tokens.
  - In this design, with a revised default description, 31 of 35 verdicts on the evaluation samples were as expected, against 28 of 35 for
    today's single call. The misses are Skips of two videos for which the samples expect Watch or Skim.
  - With ten ratings, agreement with the invented owners on ten videos they had not rated rose from 6, 5 and 1 to between 8 and 10.
  - **Limit of this evidence**: the invented owners follow clear rules and the invented videos are clear cases. Real taste is less tidy, so
    only the owner's own check can show how much ratings help them (SC-005).
- The expected verdicts of the evaluation samples follow the default description. Where a particular owner draws the line, for example
  whether a few extra details are worth the minutes, is for their ratings and the check to show, not for the samples.
- Whether a decision was close is the model's own judgement. Without what watching adds, the prototype never marked one; with it, it marked
  borderline Skips. The check shows how many wrong Skips had the mark (FR-032). If it turns out to be of little use, offering a few Skips to
  check is the alternative.
- Each gist takes more tokens: the gist step writes more, and the verdict is a second, small call that does not read the source. The tests
  measured 1.36 times today's tokens without ratings and 1.5 times with 30, counted as in SC-011. There is no room to spare, so what is sent
  of each rating has to stay short.
- The captions are kept with the rating of a deleted item although the verdict step never reads them, so that a missing list of what
  watching adds can be written for it, and a better one by a later version of Winnow. Replacing an existing list is not part of this
  feature.
- This feature replaces parts of spec 001: the gist gains what watching adds, the verdict and the marks for worthwhile parts leave the step
  that writes the gist (FR-013, FR-015), the verdict is no longer judged without the owner's interests, a verdict can be redone without
  deleting the item, and deleting a rated item keeps its rating by default (FR-008). The gist itself still cannot be redone.
- Existing gists keep the verdict they have until the owner redoes it. They get a list of what watching adds only when a redo or a check
  needs it. Writing one costs about as much as a new gist, once for each gist.
- Out of scope: offering unrated Skips for checking, correcting what watching adds by hand, writing it for existing gists that nobody
  redoes or checks, importing an exported file, choosing the model in the web UI, comparing models on the rated items, other kinds of
  content, separate tastes or access levels for different people, the general export of the library, and watching the source inside Winnow
  (a later redesign of the interface).

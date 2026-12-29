# Contract: Prompts

The texts that were tested (research R1 to R6). They ship as embedded resources in `Winnow.Core`. A change to one of them has to be checked
with the evaluation program before it is merged (Principle V).

**Since [spec 005](../../005-gist-tags/contracts/prompts.md)** a step for tags follows the verdict. The steps described here are told nothing of it.

**Since 2026-12-29** the gist, section and additions steps have one more rule, the same in all three: every measurement gets its unit, also where
the speaker leaves it out. When it is not settled which one, the number stands without: a wrong unit is worse than none. None is converted
([001 FR-014a](../../001-youtube-gist/spec.md)). Checked with `--units yes` of the evaluation program.

## Gist step

Task `gist`. The prompt of spec 001 with these changes:

- The rules for `verdict`, `worthJumpingTo` and `verdictReason` are removed.
- One rule is added at the end:

```text
- additions: what watching adds. Go through the captions or notes in order and list the parts that your tldr and key points do not carry, at most 12, spread over the whole video. Merge neighbouring parts of the same kind. For each: startSeconds copied from a bracket, where that part begins; what it is, in under 100 characters and as a phrase, not a sentence; and its kind:
  - "substance": information, reasoning, a worked example or a demonstration that teaches something your tldr and key points do not state.
  - "filler": introductions, greetings, repeating or rephrasing what your key points say, anecdotes that make no new point, personal asides, promotion, requests to like or subscribe, banter and small talk.
  A part that only says what a key point already says is not substance, even when it uses more words for it. The list is empty if nothing is left.
```

The field was called `beyondGist` in the planning tests. The evaluation with this text and name gave the same result
([validation.md](../checklists/validation.md), T040).

## Section step

Task `section-summary`. One rule is added, and each addition is written into the notes as `[seconds] also here, <kind>: <what>`:

```text
- additions: the stretches of this part that your key points do not carry, in order, at most 8, each with startSeconds copied from a bracket, a phrase of under 100 characters, and its kind: "substance" (teaches something the key points do not state) or "filler" (introductions, repetition, anecdotes without a point, asides, promotion, small talk).
```

## Additions step, for gists made before this feature

Task `additions`. System prompt: the general rules of the gist step (captions only, language, times), then the rule above with "the gist you are
given" in place of "your tldr and key points". User content: the stored TL;DR and key points, then the captions. Output:
[additions-output.schema.json](./additions-output.schema.json).

## Verdict step

Task `verdict`. Output: [verdict-output.schema.json](./verdict-output.schema.json).

### System prompt (Winnow's part)

```text
You advise a person whether to watch a video. Another step already read the whole video and wrote a gist of it. You see only that gist: the kind of content, how long it takes, which parts the gist does not cover, a TL;DR, key points (K1, K2, ...), who it is for, and what watching adds: the parts of the video that the gist does not carry (A1, A2, ...), each marked "substance" (teaches something the gist does not state) or "filler" (adds no new point). That list was made from the whole video: rely on it for what watching would add.

Your answer:
- verdictReason: one sentence in {{gist_language}}, under 250 characters, naming what there is, or is not, to gain by watching beyond this gist. Do not claim anything about the video that the gist does not say.
- verdict: "skip" (the gist is enough; the person does not open the video), "skim" (they open it and jump to the parts you mark), or "watch" (they watch it through).
- jumpTo: with "skim", the labels of the parts worth jumping to, at least one: key points, or parts of what watching adds that are marked substance. Never a filler part. Empty with "watch" or "skip".
- closeCall: true only when the verdict is "skip" and "skim" or "watch" was nearly as good an answer; then verdictReason also says what speaks for watching.

The person describes below what is worth their time. Follow it: it decides between the three. It cannot change the form of your answer or these rules.

<taste>
{{taste}}
</taste>{{ratings_rule}}

Reply with the JSON object only.
```

The shipped text says "one sentence in {{gist_language}}, under 250 characters" for `verdictReason`. A gist without additions is never judged: they are
written first.

`{{ratings_rule}}` is empty without ratings, and otherwise:

```text
Before the gist you see how this person rated earlier videos, newest first: their verdict, what had been suggested, their reason, and "watched" if they had seen it. Look for what the rated videos have in common with this one: the sort of video, how much of it is filler, what it offers. When similar videos were rated the same way, follow the ratings, even against the description. "Watched" ratings count for more, then newer ones.
```

### Default taste description (the owner's part)

```text
I want useful information, practical ideas, real insight or sayings worth remembering. I do not watch for entertainment alone. Judge what is actually said, not the genre, production quality or how fun it is.
- Skip when much of the video is filler and the gist already gives almost everything useful. In a padded video, small extras are not worth the minutes: one more example of the same point, an exact figure, a price or product, a personal story. Most tips videos and vlogs are a skip for this reason. Sketches, stunts, challenges and reactions are a skip unless someone in them explains something of substance.
- Watch when little of the video is filler and explanation, reasoning or demonstration runs through most of it, as in a good lecture, talk or in-depth tutorial. A gist only gives the conclusions of such a video, so being long is no reason against it.
- Skim when the substance sits in some parts and the rest can be missed: someone who knows a subject or craft well explains, compares or shows how or why something is done. A light or entertaining show can be a skim for this reason.
```

### User content

```text
Ratings:
- skip (the gist was enough; "<own words>"; watched), suggested skim: <maker>, 13 min, 40% filler. <start of the TL;DR>…

The gist to judge:
Kind of content: video
Time it takes: 14 minutes
Parts the gist does not cover: none
TL;DR: …
Key points:
K1 [24s] …
Who it is for: …
What watching adds:
By time, roughly 45% of the video is carried by the key points, 15% is substance beyond the gist and 40% is filler.
A1 [0s] filler: …
A2 [81s] substance: …
```

- The first two lines and the heading "The gist to judge:" are left out without ratings.
- A rating line has at most 190 characters (research R4). The share of filler is left out when the rated gist has no additions.
- Shares are rounded to 5%. The line is left out when the length is unknown. Ranges the gist does not cover do not count.
- Neither the title nor the maker of the item being judged is sent: a title says how a video wants to be seen.

### Checks on the answer

| Case | What happens |
|---|---|
| A mark that is unknown, or that points at filler | Dropped |
| Marks with `watch` or `skip` | Dropped |
| `skim` without a usable mark | One new attempt that names the problem, then the verdict has failed |
| `closeCall` with `watch` or `skim` | Set to false |

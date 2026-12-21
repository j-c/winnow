# Backlog

> **This is not a roadmap, and nothing here is a commitment.** These are ideas the owner is thinking about. Any of them may change, move or be
> dropped without notice, and the order below is only the current thinking. Work is decided when its spec is written (`/speckit-specify`).

Winnow judges what its owner brings to it. It is not a place to search for videos, and is not meant to become one.

## Current thinking on order (2026-12-14, not a commitment)

| | Idea | State |
|---|---|---|
| 1 | [Learning the owner's taste](#learning-the-owners-taste) | Probably next |
| 2 | [Web pages, then papers](#more-kinds-of-content) | After 1, which does not depend on it |
| 3 | [Best parts only](#best-parts-only), with the redesign of the interface | Research before a spec |
| 4 | Keep the grain: save and annotate highlights, browse the collection | After 3 |

Not placed: [sharing from a phone](#sharing-from-a-phone), [choosing the model in the web UI](#choosing-the-model-in-the-web-ui),
[topic brief](#topic-brief), [letting other people in](#letting-other-people-in), export, [`yt-dlp` as a separate
service](#yt-dlp-as-a-separate-service). Parked: [following channels](#following-channels).

## Learning the owner's taste

**Why.** The watch / skim / skip suggestion should learn from the suggestions the owner overrides. Today one taste is written into the
prompt inside the app (`gist.system.txt`: useful information, not entertainment alone), so every Winnow has the same one, and changing it
needs a new build.

**Scope to consider**

1. **Overrides**: on a gist, say what the verdict should have been, with an optional reason. Agreeing counts too.
2. **Taste as the owner's data**: the description of what is worth their time moves out of the prompt and into something the owner can read,
   correct, export and reset.
3. **A verdict step of its own**: one call writes the gist and the verdict today. Splitting them keeps the owner's taste away from
   the facts, and a verdict can be redone without a new gist.
4. **Learning from overrides**: give the model the taste description and the most relevant past overrides. No model training, so it works with
   every provider.
5. **Showing that it helps**: replay the rated items and show how often the verdict agrees, before and after.

Works from what any gist has (TL;DR, key points, audience) and not from video details, so that other kinds of content can use it later. The
kind of content and the time it takes are recorded with each override: ten minutes of reading and an hour of video are different decisions.

**Open questions**

- A wrong "skip" is never corrected if the owner does not open the video. Should some skips be put up for checking?
- How many overrides are needed before they help, and which ones are relevant to a new item?

The constitution has the rules for this since v1.4.0: Principle II (one taste per copy), IV (taste never changes the gist) and VI (taste is
the owner's data).

**What is known (2026-12-13).** Four test videos with an expected verdict, 25 runs for each model and prompt:

| Verdicts as expected | Prompt in use | Reworded prompt |
|---|---|---|
| `gpt-6.1-sol` | 25 | 25 |
| Claude Haiku 5.5 | 22 | 23 |
| Claude Sonnet 5.5 | 14 | 21 |
| Claude Opus 5.5 | 14 | 19 |

So wording explains much of the difference between models, but not all of it, and it trades one video for another: the rewording
fixed a "watch" (Opus 0 to 9 of 10, Sonnet 1 to 10 of 10) and made both models skip a video that should be "skim"
(Opus 4 to 0 of 5, Sonnet 3 to 1 of 5). A larger or dearer model did not match better. The reworded prompt was tried on the same four videos
it was written for; it needs others before it is used. Its changes to `gist.system.txt`:

- "watch", added: *An introduction, personal stories and a closing are normal and are no reason to choose "skim": if useful key
  points are spread over most of the video's length, choose "watch".*
- "skim", added: the useful parts *together take clearly less than half of the video*.
- Attribution, added: *When someone asks for a score or opinion and an answer follows, the captions do not show who answered: write
  "it gets 3 out of 10", not "he gives it 3".* Claude Sonnet 5.5 still credited the wrong
  speaker in most runs; Claude Opus 5.5 did not with either prompt.

## More kinds of content

Web pages first, then academic papers (PDF). Videos stay the main use, because they take the most time. Later: podcasts and videos without captions,
which need transcription.

An item is a YouTube video throughout the app today: its identity, its details, and the time in seconds that every key point links to. Other
kinds need their own identity, their own way to point into the source (heading, paragraph, page) and a verdict in their own words (read, not
watch). An article that is cut off or behind a paywall has to say so.

## Best parts only

Get the valuable parts of a video without watching all of it. To research before writing a spec:

- **In the app**: play only the parts worth jumping to; a transcript that reads well (the current one is very hard to read for a talk).
- **Through MCP**: let the owner's own AI assistant read Winnow's gists and transcripts, and ask it about a video there. Needs API tokens.

They may turn out to be two features and not two ways to build one. Goes together with redesigning the interface, which also reopens the
choice of UI technology.

Design research for the redesign (2026-12-21): [docs/design/interface-redesign](./design/interface-redesign/README.md), with mockups.

## Sharing from a phone

Send a video to Winnow from the YouTube app's share menu, without copying a link. Worth doing if the owner often finds that they want to add
videos from a phone. The phone has to be able to reach Winnow.

## Choosing the model in the web UI

Today the model is deployer configuration. Let the owner switch between equivalent models, with optional prompt wording per model, and
compare a candidate on the rated items before switching. Follows from [learning the owner's taste](#learning-the-owners-taste), which provides the
rated items.

## Topic brief

One summary of what several sources say about the same subject: where they agree, where they differ, and which one is worth the time. Wait
and see whether the owner collects several items on one topic; probably most useful for articles, opinion pieces and papers.

## Letting other people in

Winnow is a personal app: one person per copy. Whether others may read or contribute (which includes rating) is up to whoever runs the copy.
That would mean three roles: read, contribute and administer. Not needed by the owner, who is the only user of their copy, so not to be built
until somebody needs it. Today everyone who gets in can do everything, and sign-in through OpenID Connect admits exactly one person.

## Following channels

Parked on 2026-12-14: the owner doubts that it would bring much. Gist new videos from chosen channels automatically. YouTube publishes each
channel's latest 15 videos as a feed that needs no key (tried on three channels).

## `yt-dlp` as a separate service

**Why.** `yt-dlp` runs inside Winnow's container as the same user, so a bad `yt-dlp` release could read Winnow's secrets (the model's API
key, the password hash) and its database, which records what the owner brings to it. Since 2026-12-16 an automatic update waits until a
release is 3 days old, which lowers that risk without removing it.

**Scope to consider**: run `yt-dlp` in a container of its own, with no secrets and no access to Winnow's data, and have Winnow ask it for
captions. Keep an image with `yt-dlp` inside, as today, for those who prefer one container and accept the risk.

## A translation can be taken for the original captions

When YouTube does not report a video's language and there are no automatic captions, the first human track is used, and that can
be a translation. Seen with `YihqZLN8NhI`, which lists `en-GB` before `de` and appears to be in German. Should be rare.

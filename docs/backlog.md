# Backlog

> **This is not a roadmap, and nothing here is a commitment.** These are ideas the owner is thinking about. Any of them may change, move or be
> dropped without notice, and the order below is only the current thinking. Work is decided when its spec is written (`/speckit-specify`).

Winnow judges what its owner brings to it. It is not a place to search for videos, and is not meant to become one.

## Current thinking on order (2026-12-14, not a commitment)

| | Idea | State |
|---|---|---|
| 1 | [Learning the owner's taste](#learning-the-owners-taste) | Has a spec: [003](../specs/003-owner-taste/spec.md) |
| 2 | [Web pages, then papers](#more-kinds-of-content) | After 1, which does not depend on it |
| 3 | [Best parts only](#best-parts-only), with the redesign of the interface | Three steps done: the new layouts, [004](../specs/004-interface-rearchitecture/spec.md), playing videos inside Winnow, [006](../specs/006-video-player/spec.md), and playing only the marked points, [007](../specs/007-marked-points/spec.md) |
| 4 | Keep the grain: save and annotate highlights, browse the collection | After 3 |

Next (the owner, 2027-01-02): being told when a gist is ready, which has a spec, [011](../specs/011-video-notifications/spec.md), then [what the settings
offer without a secure address](#what-the-settings-offer-without-a-secure-address).

Not placed: [more ways to add a video](#more-ways-to-add-a-video), [choosing the model in the web UI](#choosing-the-model-in-the-web-ui),
[topic brief](#topic-brief), [letting other people in](#letting-other-people-in), export, [`yt-dlp` as a separate
service](#yt-dlp-as-a-separate-service). Parked: [following channels](#following-channels).

## Learning the owner's taste

Has a spec: [003](../specs/003-owner-taste/spec.md). Left for later:

- **Wrong skips.** A Skip that is wrong is only corrected if the owner opens the video. Winnow marks close calls, and the check counts how many wrong
  Skips had the mark. If that helps too little, a few Skips could be put up for checking.
- **Which ratings to use beyond the limit.** Today: same channel, then similar length, then newest. What the owner's own check shows may suggest
  something better.
- **Bringing an export back in.** The export can be read without Winnow, but Winnow cannot import it.

## Tags

Gists have tags since [005](../specs/005-gist-tags/spec.md), made by the model and kept in one spelling. Left for later:

- **Grouping** by tag. Filtering by tag is part of [searching](#searching).
- **Tags of the owner's own**, and joining or renaming tags.
- **Different tags from gists made at the same time.** Two gists on one subject do not see each other's tags while both are being made.
- **Other languages.** Tags are in English only.
- **Reprocessing many gists at once**, for example all without tags.
- **"Best for"**: remove it, if the tags turn out to be enough.
- **"Suggest again" beside "Reprocess"**: two entries of one menu that both ask the model again. Whether one is enough shows with use.

## Searching

Searching and filtering the library has a spec: [009](../specs/009-library-search/spec.md). Left for later:

- **Transcripts**, to get a direct quote, above all from talks and lectures. The result is a passage in its own words, with its time and a way to that
  moment of the video, and not only the gist that it is in. Captions often have no punctuation and misspell names, so the search has to tolerate that. A
  quote that comes from automatic captions has to say so.
- **Another order than newest first**, and how much a word may differ to count as similar. Both are to be looked at after some use. Today a word of 4
  to 7 letters may have one mistake and a longer one two, so "bicylce" finds "bicycle", and "bycicle", which has two, does not.
- **From a tag on a gist to all gists with that tag.** Today a press on a tag opens the line that it stands in. Each tag would
  need an area of its own to press.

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

They may turn out to be two features and not two ways to build one.

Design research for the redesign (2026-12-21): [docs/design/interface-redesign](./design/interface-redesign/README.md), with mockups. Its first
step has a spec: [004](../specs/004-interface-rearchitecture/spec.md) brought the four layouts, the colours and a new technology with the functions
there were. The second, [006](../specs/006-video-player/spec.md), brought the player and following along. The third,
[007](../specs/007-marked-points/spec.md), plays only the marked points, shows on a strip where they are, and follows the transcript. Left for the
specs after it: a transcript in paragraphs, previous and next gist, resume positions, settings, export, archived copies and key point
pictures.

The settings are in groups since [010](../specs/010-settings-redesign/spec.md), which also says where each planned setting will go and how it is
added ([contracts/settings.md](../specs/010-settings-redesign/contracts/settings.md)).

Less urgent since 2026-12-29: the transcript in paragraphs, because the new layout makes the present one reasonable, and previous and next gist with
resume positions, because a gist is usually reviewed soon after it was made, one at a time.

From specs 006 and 007, the player:

- **The phone's watch view** of the design research, with the whole screen for the video and tabs under it. For now the player is docked above the gist.
- **Archived copies** would also help with videos that YouTube does not play on other pages, or that are gone. Those only open on YouTube today.
- The rating can be shown a second time at the end of a video; it is one component.
- **If the player stops answering.** Winnow speaks to it with messages that YouTube does not document. When they break and that is hard to repair,
  YouTube's own script is the way to look at again, although it gets all rights of Winnow's page
  ([research R1](../specs/006-video-player/research.md#r1-speaking-to-the-player)).
- **Buttons for 10 seconds back and ahead, and for the speed**, outside of the player. Its own controls have both.
- **If an advertisement plays.** None has come so far, so it is not known what the player says meanwhile. Nothing should be "Now playing" while it runs,
  and it should not count towards the watched mark. If it does, the player's state and the length of the video may tell the two apart.

From spec 004, for previous and next gist:

- **The list follows the open gist**: when a gist is opened from a rating, a bookmark or a repeated link, the list jumps to its place and shows the
  newer and older ones around it. In 004 it stays where it is. The library has to load in both directions for it, which previous and next need as
  well.

## More ways to add a video

A button for Edge and Chrome, and the share menu of an Android phone, have a spec: [008](../specs/008-add-from-youtube/spec.md). Left out of it:

- **The button in the stores** of Edge and Chrome. It would be installed with one press and would update by itself. It needs a developer account, a
  review of each version, and a privacy statement. Worth it if others want the button.
- **Tokens for the API**, so that something without a browser session can add videos, such as an iPhone shortcut or a script.
- **Keeping what is shared without a connection**, and adding it later. The owner decided against it for now: the phone says that it cannot connect.
- **Firefox**, on the computer and on Android. Its extensions are signed by Mozilla, also those that are in no store.

## What the settings offer without a secure address

The next spec after notifications (the owner, 2027-01-02). Notifications and installing Winnow on a phone only work at an address with https. Opened
at one with http, the settings should still show both, but greyed out and unable to be used, with a sign that they are not available over http. Today
only a note under "On an Android phone" says so, and the steps below it look as if they worked.

To settle in the spec: the sign must not rely on colour alone and has to reach a screen reader, what is greyed still has to be readable, and the
browser button for the computer stays as it is, because it works over http too.

## Choosing the model in the web UI

Today the model is deployer configuration. Let the owner switch between equivalent models, with optional prompt wording per model, and
compare a candidate on the rated items before switching. Follows from [learning the owner's taste](#learning-the-owners-taste), which provides the
rated items.

**What is known (2026-12-13, with the prompt of v0.1.0, which wrote the gist and the verdict in one call).** Four test videos with an expected verdict, 25 runs for each model and prompt:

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

# Contract: Web Interface

Changes the [contract of spec 004](../../004-interface-rearchitecture/contracts/ui.md). Everything that is not named here stays.

## The gist, in order

1. Title; channel with its link, length
2. **The line**: verdict, "Close call", tags, chevron
3. On a phone the picture with "Watch on YouTube"
4. TL;DR
5. Key points, and everything after them as before
6. At the end: **Reprocess** and **Delete**. *After v0.5.0 they moved into the
   [menu at the top](../../004-interface-rearchitecture/contracts/ui.md#the-gist-in-order), with "Suggest again"*

An item without a gist has no line: the picture follows the title, as today.

## The line

| | Closed | Open |
|---|---|---|
| Tags | At most 3 on a phone and tablet, 4 on laptop and desktop, 5 on 21:9, and only as many as fit two lines | All, on as many lines as they need |
| The rest | "+2" at the end | |
| "Best for …" | No | Yes, first |
| Reason, buttons, ready-made reasons, "Clear" | No | Yes, as before |

- Order in a row: verdict, "Close call", tags, "+2". The chevron stays at the right of the first row.
- **Tag**: flat grey, 13 px, slightly rounded corners, no border, no underline, no pointer of its own. The verdict stays an outlined pill in its
  colour and in bold. "+2" is plain muted text.
- The pill is always as wide as "Watch" with the sign of the owner's own verdict, so rating moves no tag. It is
  narrower beside "Close call": those words go away with a rating, and the tags move anyway.
- One tag is always shown. It is cut with "…" only when it alone is wider than the line.
- A tap anywhere on the line opens it, also on a tag.
- No tags: the line has the verdict alone. No verdict: "No verdict yet", with the tags after it.
- "Making a new suggestion…" and its failure stand directly under the line, also when it is closed.
- **"Saving…" and "Saved"** stand in the open part, beside the small heading "Your verdict" above the buttons. "Not saved" stays where it is.

## Reprocess

| State | Shown under the line with the channel (until v0.5.0 at the end of the gist) |
|---|---|
| None | Nothing. "Reprocess" is in the menu |
| Pending | "Making this gist again… You can go on reading this one." "Reprocess" cannot be chosen |
| Failed | "This gist could not be made again.", the reason, and "Try again" |

- It does not ask first.
- While it is pending, "Suggest again" cannot be chosen.
- The new gist takes the place of the old one without reloading. What is unfolded stays unfolded, and what is being read stays where it is (004
  FR-024).

## Screen readers

- The verdict comes first, then a list named "Tags". Tags that are not shown are not read; the last entry says "2 more tags".
- The chevron keeps its name and says whether it is open.
- Polite messages: "The new gist is there." and "The gist could not be made again." The message about a new suggestion is left out then.

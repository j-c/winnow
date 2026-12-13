# Backlog

Ideas for later specs. Nothing here is designed or promised; a spec starts with `/speckit-specify`.

## Switching models and learning the owner's verdicts

**Why.** The owner wants to switch between equivalent models, adjust the prompts when a model needs it, and have the
watch / skim / skip suggestion learn from the suggestions they override, not depend on a system prompt alone. Today the model is
deployer configuration, and there is one set of prompts, shipped inside the assembly.

**Scope to consider**

1. **Overrides**: on a gist, say what the verdict should have been, with an optional reason.
2. **Learning from overrides**: give the model the most relevant past overrides as examples. No model training, so it works with
   every provider.
3. **A verdict step of its own**: one call writes the gist and the verdict today. Splitting them keeps the owner's taste away from
   the facts, and a verdict can be redone without a new gist.
4. **Model choice in the web UI**, with optional prompt wording per model.
5. **A comparison before switching**: run a candidate model on videos the owner has rated and show how often it agrees.

**Open questions**

- A wrong "skip" is never corrected if the owner does not open the video. Should some skips be put up for checking?
- How many overrides are needed before they help, and which ones are relevant to a new video?

**What is known (2026-12-13).** Four videos rated by the owner, 25 runs for each model and prompt:

| Verdicts that match the owner's | Prompt in use | Reworded prompt |
|---|---|---|
| `gpt-6.1-sol` | 25 | 25 |
| Claude Haiku 5.5 | 22 | 23 |
| Claude Sonnet 5.5 | 14 | 21 |

So wording explains much of the difference between models, but not all of it. The reworded prompt was tried on the same four videos
it was written for; it needs more rated videos before it is used. Its changes to `gist.system.txt`:

- "watch", added: *An introduction, personal stories and a closing are normal and are no reason to choose "skim": if useful key
  points are spread over most of the video's length, choose "watch".*
- "skim", added: the useful parts *together take clearly less than half of the video*.
- Attribution, added: *When someone asks for a score or opinion and an answer follows, the captions do not show who answered: write
  "it gets 3 out of 10", not "he gives it 3".* Claude Sonnet 5.5 still named a speaker in most runs.

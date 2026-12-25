# Contract: Web UI Changes

**Replaced by** [spec 004](../../004-interface-rearchitecture/contracts/ui.md) on 2026-12-24: the addresses, the order of the gist page, the words of
the rating, the taste page and the check, with all their states, are there. How the pages of v0.2.0 worked is in this file's history.

What spec 004 changed in the behaviour that this spec describes:

- The owner's own words are saved with a button. The verdict and the ready-made reasons are saved with the tap, as before.
- The questions before deleting, forgetting and resetting are dialogs on the page, not pages of their own.
- A gist page keeps its connection for live changes, so a new suggestion shows without loading the page again.

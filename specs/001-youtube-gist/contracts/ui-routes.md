# Contract: Web UI Routes

**Replaced by** [spec 004](../../004-interface-rearchitecture/contracts/ui.md) on 2026-12-24: the addresses, the layouts and what each page shows are
there. The pages were made on the server until v0.2.1; how they worked is in this file's history.

These rules of this contract still hold:

- When sign-in is on, every page except `/login`, the callback of the provider and `/healthz` needs a session. A page asked for without one leads to
  the login and back afterwards (FR-030). Every change needs an antiforgery token.
- Mobile first, usable at 360 px wide without scrolling sideways (FR-039), touch targets of at least 44×44 px, light and dark follow the system.
- A partial gist lists the times that it does not cover. Captions made by a machine or in another language are pointed out.

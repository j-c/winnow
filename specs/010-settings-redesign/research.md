# Research: Settings That Are Easy to Find and Easy to Grow

## R1. A list of groups on a phone, not one scrolling page

**Decision**: On a phone `/settings` is the list of groups, and each group is a page of its own. From the tablet layout on, the list stands beside the
open group.

**Rationale**: The design research of 2026-12-21 had one scrolling page on a phone with headings between the groups. That works for short groups of
switches. Winnow's groups are long: the steps to install the button fill about two screens of a phone, the description is a field of twelve lines, and
seven groups are planned. One page would again be the problem the owner described. A list of groups with one line each is how the settings of phones
themselves work, so it is familiar, and each group gets an address that can be bookmarked.

**Alternatives considered**: one page with headings that fold open (hides the structure from search in the page, and a folded group cannot be linked
to); one page with a row of jumps at its top (a row of seven does not fit 320 px, and the page stays long).

## R2. One list of groups decides everything

**Decision**: `ui/src/settings/groups.ts` is the only list. The router builds the address of each group from it, and only those addresses are groups;
the list on screen, the headings and the titles come from the same entries. The server answers every `/settings/{group}` with the page.

**Rationale**: Adding a group should be one change (FR-010). The server listing the groups as well would be a second place to keep in step, and a
wrong address already gets "There is no such page" from the interface.

## R3. Where the planned settings' values live

**Decision**: three kinds, in [contracts/settings.md](./contracts/settings.md#three-kinds-of-setting): preferences of a device in the browser, owner's
settings in one table with an API per group, and configuration of the deployer as today, shown read-only where useful.

**Rationale**: The planned settings are of all three kinds. A theme is about the screen in front of the owner, and keeping it per browser is what
phones and computers do themselves. Prompts of the owner's own change gists, so they belong with the owner's data and its export. Providers, keys and
the folder of archived videos belong to whoever runs the container, and moving them into the database would mean that a wrong value in the page can stop
Winnow from starting, with no way back but the database.

## R4. Keys typed into the page

**Decision**: not in this spec. The contract names what it would take.

**Rationale**: Principle VI says that secrets come from secret files or "an equivalent dedicated secrets store", and that no answer of the API or page
contains them. A key kept in Winnow's own database, encrypted and only ever written, could count as such a store, but that is an interpretation of the
constitution and so the owner's to make, through an amendment, when the models group is specified.

## R5. No form drawn from a description of fields

**Decision**: each group is a component with its own sections.

**Rationale**: With two groups (a long text with its history, and instructions with a download) there are no two settings that look alike. A generator
would be one more thing to learn and keep right, and would not draw either of them. When several groups of simple values exist, it can be considered
then (Principle II).

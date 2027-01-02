# Feature Specification: Settings That Are Easy to Find and Easy to Grow

**Feature Branch**: `010-settings-redesign`

**Created**: 2027-01-01

**Status**: First round merged (#47, 2027-01-01), not released. Second round (2027-01-02: System, Ratings and Integrations as tabs) on the branch
`010-settings-regroup`, waiting for the owner

**Input**: User description: "the settings page is not great. redesign it to be more user friendly. Also consider how we'd add new config/settings to
it along the way (planned: LLM service/url/auth/etc' additional prompts; tag management; import/export; backups; path to downloaded videos/media;
light/dark theme). the "your ratings" should be moved into its own view/page (could be linked from settings) rather than displayed in full within the
settings page."

## Clarifications

### Session 2027-01-01

- Q: A phone gets a list of groups, not the one scrolling page of the design research. Is that right? → A: That's fine.
- Q: Would typing an API key into the page conflict with Principle VI? → A: No. Project secrets come from secret files; runtime secrets may come
  from the settings, handled as secrets. Not a blocker, as neither is built beyond the secret files yet.
- Q: Which planned setting comes first? → A: Light or dark.

### Session 2027-01-02

After trying the first round, the owner wrote: "the tabs on the laptop view actaully looks quite bad. also, switching from "your taste" to "adding
videos" causes the layout to jump alittle left/right due to the added scroll bar. i want you to rearrange the menu: System (where all settings go, e.g.
theme, LLM config, the "what is worth your time"; "Does it help?"; Export), Ratings ("Your ratings" here rather than linked to from a menu),
Integrations (the "adding videos"; future MCP and API config)."

- The groups are **System**, **Ratings** and **Integrations**, in this order. Their addresses replace those of the first round, which was never
  released, so FR-010 is kept. The old `/taste/ratings` of a day leads to `/settings/ratings`.
- On larger screens the groups are tabs above the open group, not a column beside it (FR-003).
- The page MUST NOT move sideways when a group is longer than the window and the other is not (FR-011).

## Assumptions

These choices were made for the owner before the clarifications above, and each can be changed:

- The design research ([docs/design/interface-redesign](../../docs/design/interface-redesign/README.md#decisions-2026-12-21)) has one scrolling page on
  a phone. This spec gives the phone a list of groups instead, each opening its own page, because the groups are long (the steps for the button alone
  fill two screens) and more are planned. On larger screens it follows the research: the groups in a list on the left, the open group on the right.
- No planned setting is shown before it is built: no empty groups and no "coming soon". Where each of them will go is decided now
  ([contracts/settings.md](./contracts/settings.md#the-planned-settings)).
- The export of the taste stays with the taste. An export and import of everything, and backups, will be a group of their own.
- The way back from a group to the list of groups on a phone is a link above its heading. The bar keeps "Winnow", so that the library stays one press away.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Find a setting without scrolling through all of them (Priority: P1)

I want to change my description of what is worth my time. On my phone I press the gear, see a short list, "Your taste" and "Adding videos", each with a
line on what is in it, and press the first. Only my taste is on that page. On the laptop the list stays on the left, and I move from one group to the
other in one press.

**Why this priority**: Today everything is one long page: the description, every rating ever given, the check, the export and two sets of install steps.
With each rating and each planned setting it gets longer. Finding one thing means scrolling past all the others.

**Independent Test**: On a phone and on a laptop, open the settings from the bar and reach each group. Count the presses, and check that each group has
its own address that survives a reload.

**Acceptance Scenarios**:

1. **Given** a phone, **When** I open the settings, **Then** I see the list of groups, each with its name and one line on what is in it, and at its end
   which Winnow this is.
2. **Given** a phone, **When** I press a group, **Then** it opens as a page of its own, with a way back to the list above its heading, and Back leads
   there as well.
3. **Given** a tablet or a larger screen, **When** I open the settings, **Then** the groups are tabs above the first group, which is open, and the
   tabs show which one is open.
4. **Given** a larger screen, **When** I press another tab, **Then** its group opens under the tabs, without the page moving sideways, the focus stays
   on the tab for my next choice,
   and a screen reader says the name of the group.
5. **Given** any group, **When** I reload the page or open its address in a new tab, **Then** the same group is open.
6. **Given** an address of a group that does not exist, **Then** the page says that there is no such page.
7. **Given** words in my description that are not saved, **When** I go to another group, **Then** Winnow asks before it leaves them, as on every other way
   out.

---

### User Story 2 - See my ratings on a page of their own (Priority: P1)

I open my taste and see that I have rated 45 gists, with a button to see them. The list of ratings has its own page, where I can correct one, remove
one, or forget them all, and come back to the same place in the list.

**Why this priority**: The ratings make up most of the length of today's page, and they are a list to browse, not a setting. The owner asked for this in
so many words.

**Independent Test**: With 45 ratings, open the taste, then the ratings, correct one far down, come back, remove the rating of a deleted gist, and forget
all of them.

**Acceptance Scenarios**:

1. **Given** ratings, **When** I open System, **Then** none of them is listed there. *(Since 2027-01-02 System no longer counts them: the ratings are a
   group of their own.)*
2. **Given** no ratings, **When** I open Ratings, **Then** it says "None yet", as the list did.
3. **Given** the group Ratings, **Then** it has everything the list in the settings had: newest first, older ones as I scroll, the way to each gist
   or video, "Correct or remove", and "Forget all ratings…".
4. **Given** I correct a rating, **When** I go back, **Then** I am at the same place in the list, with the corrected rating.
5. **Given** I remove a rating, **Then** I am back on the page of the ratings, without it.

---

### User Story 3 - A new setting has an obvious place (Priority: P2)

Later Winnow gets a theme, the choice of the model, prompts of my own, tags to manage, import, export and backups, and where the archived videos are kept.
Each of them joins a group in the list, or a new group, and looks and behaves like the others. Nothing that I know moves.

**Why this priority**: The owner wants the settings to grow without another redesign. The groups of User Story 1 are the structure that grows; this story
is about keeping it that way.

**Independent Test**: Add a group for a test, and check that the list, its address, its heading and its title follow from it alone. Check that every
planned setting has a group and a kind of storage in [contracts/settings.md](./contracts/settings.md).

**Acceptance Scenarios**:

1. **Given** a new group, **Then** it is in the list, in its place, with its own address, heading and title, without any other change.
2. **Given** the groups that there are, **Then** their addresses stay the same when others are added.

### Edge Cases

- A phone's window becomes as wide as a tablet's while the list of groups is open: the first group opens beside the list, as if the settings had been
  opened there.
- A larger window becomes as narrow as a phone's while a group is open: the group stays, with the way back to the list above its heading.
- The ratings cannot be loaded on the taste: it says so and offers to try again, and the rest of the taste works.
- Forgetting all ratings on their page: the taste says "None yet" the next time it is opened.
- The list of groups on a phone is reached from the bar with one press, and each group with two.
- There is no version (no image): the end of the list of groups is the last group.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: The settings MUST be divided into groups. Each group MUST have a name, one line on what is in it, and an address of its own that can be
  bookmarked, reloaded and opened in a new tab.
- **FR-002**: On a phone, the start of the settings MUST be the list of groups, with the line of each. Each group MUST open as its own page with a way
  back to the list above its heading. The bar MUST keep its way to the library.
- **FR-003**: On tablets and larger screens, the groups MUST be tabs above the open group, under "Settings", with the open one marked. The start of the settings
  MUST open the first group. Choosing another group MUST keep the focus in the list and have its name said to screen readers.
- **FR-004**: There MUST be three groups today: **System** (what is worth your time, the check "Does it help?", the export; later the theme and
  the models), **Ratings** (the list of FR-006) and **Integrations** (adding videos as in spec 008: the button for Edge and Chrome, and the share
  menu of Android, with the only offer to install Winnow; later MCP and the API).
- **FR-005**: Which Winnow this is MUST stand small and grey at the end of the list of groups on a phone, and at the end of the settings elsewhere.
- **FR-006**: The ratings MUST be a group of their own, with everything the list in the settings had: newest first, older ones as one scrolls, the
  way to each gist or video, the way to correct or remove each, and "Forget all ratings…". The page of one rating MUST lead back to the page of the ratings, also after the rating was removed, and coming back MUST keep the
  place in the list.
- **FR-007**: An address under the settings that is no group MUST show that there is no such page.
- **FR-008**: Words that are not saved MUST be asked about before they are left, also when another group is chosen.
- **FR-009**: A setting MUST NOT be shown before it works. No group may be empty.
- **FR-010**: A new group MUST need nothing but itself to be listed, addressed, headed and titled, and the address of a group MUST NOT change once
  released. How a setting is added, and where its value is kept, MUST follow [contracts/settings.md](./contracts/settings.md).
- **FR-011**: Going from one group to another MUST NOT move the page sideways, also when only one of them is longer than the window.

### Key Entities

- **Group**: a part of the settings about one subject. Name, one line on what is in it, address, and its sections. Their order is the order of the list.
- **Section**: a part of a group with a heading, a sentence on what it does, and its controls.

## Success Criteria *(mandatory)*

- **SC-001**: From anywhere in Winnow, every group is reached in two presses or fewer on a phone, and in one or two on larger screens.
- **SC-002**: The owner finds the settings easier to use than before. Open until the owner has tried them.
- **SC-003**: The longest group on a phone is the install steps of "Adding videos", and no group lists ratings.
- **SC-004**: Adding a group changes one list and adds one component; the addresses, the list of groups, the titles and the server need no change.

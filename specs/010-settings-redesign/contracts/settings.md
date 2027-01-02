# Contract: How the Settings Grow

This is the answer to "how we'd add new config/settings along the way". It is binding for every spec that adds a setting: such a spec says which group
the setting joins and which kind it is, and its plan follows the rules here or says in Complexity Tracking why not.

## Adding a group

1. Write its sections as one component, `ui/src/settings/{Name}Settings.vue`:
   - the root is `<div class="settings-sections">`;
   - it may open with one sentence, `<p class="muted">`, on what the group is for;
   - then one `<section>` for each part, each with an `<h2>`, a sentence on what it does, and its controls. A part of a part is a `<section>` with an
     `<h3>` inside it, as the ways of adding videos are. The `<h1>` is the group's name, and the page adds it.
   - Before a new group, see whether the setting belongs in one that there is: most go under System, and what connects other programs under
     Integrations (the owner, 2027-01-02).
2. Add one entry to `groups` in `ui/src/settings/groups.ts`, at its place in the list:
   - `id`: the last part of the address, lower case with hyphens. It never changes once released, because it may be bookmarked;
   - `title`: the name in the list, the heading and the title of the tab;
   - `summary`: one line for the list on a phone, without a full stop;
   - `content`: the component;
   - `kept`, only for a long list that one leaves to look at one of its items: the group then stays as it was, as Ratings does.
3. Test it: `ui/tests/settings.test.ts` names the groups in their order, and the browser tests of the group go under `tests/Winnow.E2E.Tests/`.

Nothing else changes. The address `/settings/{id}`, the list of groups, the heading, the title of the tab, the way back on a phone, the place that
Winnow keeps while reading and the server's answer to the address all follow from the entry.

## Adding a setting

### Three kinds of setting

First decide which kind it is. A setting has one kind.

| Kind | Who changes it | Where its value lives | How it is read | Examples |
|---|---|---|---|---|
| **Preference of a device** | The owner, for this browser | The browser's `localStorage`, under `winnow.{name}` | One module, `ui/src/state/preferences.ts`, added with the first one | Light or dark |
| **Owner's setting** | The owner, on the page | The database: one table `Settings` with a key per group, its value as JSON, and when it changed. Both SQLite and PostgreSQL, with a migration for each. A runtime secret is kept encrypted (see [Secrets](#secrets)) | `GET` and `PUT /api/v1/settings/{group}`, in the description of the API. In `Winnow.Core` one record per group with its defaults and its rules | Prompts of the owner's own, a provider and its key added on the page |
| **Configuration of the deployer** | Whoever runs Winnow | Environment values and secret files ([docs/configuration.md](../../../docs/configuration.md)) | Read at the start, as today | Providers and keys set up by the deployer, sign-in, database, session key, where archived videos are kept |

- A preference of a device follows the owner only on that browser. It is for what depends on the screen, such as the theme, and never for what changes
  gists, suggestions or data.
- An owner's setting is the owner's data: it is in the export of everything (Principle VI), and its page says when a change counts (usually "from the
  next gist on").
- A value that the deployer sets may be the default of an owner's setting. Then the owner's value wins, and the page says where the value in use comes
  from ("Set by whoever runs Winnow") and offers to go back to it.
- Configuration of the deployer may be shown on the page, read-only, where it helps the owner: which model writes gists, where archived videos are
  kept and how much room they take. It is never changed there.

### Secrets

Secrets are handled according to where they belong (the owner, 2027-01-01):

- **Project secrets**, which Winnow needs to start and which the deployer sets up (the database connection, the sign-in, the session key, and the
  keys of providers in the configuration), come from secret files, as today and as Principle VI says.
- **Runtime secrets**, which the owner adds while Winnow runs (such as the key of a provider added in the Models group), may come from the
  settings. They are still handled as secrets: kept encrypted with Winnow's own data protection key, only ever written and never read back, never
  in an answer of the API, a page, a log or the export. The page says whether one is set, and offers to replace or remove it.

This is the owner's reading of Principle VI, so the models group needs no amendment for it. Neither kind is built yet beyond the secret files.

### Rules and saving

- The rules of a value (its range, length, which choices there are) are in `Winnow.Core`, once, and the API refuses what breaks them with a message in
  plain words. The page shows that message, as it does for the description today.
- A choice (a switch, one of a few) is saved with the press and says "Saved", as a rating does. Text is saved with "Save", and words that are not saved
  are asked about before they are left (`ui/src/state/drafts.ts`).
- Each control has a visible label, one sentence of help where it is not obvious, and works with the keyboard and a screen reader. On a phone it is at
  least 44 px high, as everything else.
- A change made in another tab or on another device shows when the page is opened or comes back into view, as the description does.

### Controls

Only what a setting needs, built with the first setting that needs it, in `ui/src/parts/`: a choice of a few (radio buttons that look like one row of
buttons), a switch (a checkbox with its label), text (`DraftField.vue`, which exists), and a list with add, rename and remove (for tags).

## The planned settings

Where each setting that the owner has planned will go. A group appears only when its first setting works (FR-009).

| Planned | Group | Kind | Notes |
|---|---|---|---|
| Light or dark | **System** | Preference of a device | **The first new setting** (the owner, 2027-01-01). System, light or dark. The colours already follow the system with `light-dark()` in `tokens.css`; the choice only sets `color-scheme` on the page |
| Service, address and sign-in of the models | **System** | Configuration of the deployer, shown read-only; those added on the page are owner's settings | The providers, the model of each task, and whether a key is set. A key added on the page is a runtime secret (see [Secrets](#secrets)) |
| Prompts of the owner's own | **System** | Owner's setting | Words added to Winnow's own prompt of a task. A limit on length. Worth checking against the evaluation samples (Principle V) |
| Managing tags | **System**, or a group **Tags** of its own once it is long | Actions on data | Renaming, joining and removing change gists, not a value. It lists the tags with their number of gists |
| Import and export | **System**, under "Export" | Actions | The export of everything (Principle VI) and bringing one back, beside the export of the taste |
| Backups | **System** | Configuration of the deployer (where, how often) and an action (one now) | With SQLite a copy of the file; with PostgreSQL the page says that the database's own backups apply |
| Where downloaded videos are kept | **System** | Configuration of the deployer, shown read-only | A folder in the container on a volume. The page shows it and the room used. The quality to keep could be an owner's setting |
| A server for MCP | **Integrations** | Owner's setting, with a runtime secret | The owner, 2027-01-02. Whether it is on, its address, and the token a client needs |
| Tokens for the API | **Integrations** | Owner's setting, runtime secrets | The owner, 2027-01-02. Made, named and revoked on the page; each shown once |

The groups stay System, Ratings and Integrations (the owner, 2027-01-02). System gets a section for each subject, and a subject that outgrows
its section may become a group of its own.

## What is deliberately not built now

- No table, API or store of preferences: none of the two groups needs one, and the first setting of each kind brings its own (Principle II).
- No form that is drawn from a description of fields. The groups differ too much (a long text, steps to follow, a list of tags) for that to save work
  with so few settings. It can come when many settings look alike.

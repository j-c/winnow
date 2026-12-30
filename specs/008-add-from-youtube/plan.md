# Implementation Plan: Add a Video Straight From YouTube

**Branch**: `008-add-from-youtube` | **Date**: 2026-12-30 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/008-add-from-youtube/spec.md`

## Summary

On an Android phone, Winnow can be installed from the browser and then stands in the share menu. On a computer, a small extension for Edge and Chrome
adds a video by right-click or with its button. Both use the session that the browser has.

The server gets one new address, `/add`. It decides who sent a video: what the owner shared is added at once, and what another website sent only fills the
field for links. Everything else uses the HTTP API as it is.

What was uncertain was tried or looked up first ([research.md](./research.md)). It changed the design twice: a shared video has to arrive as a form,
because Chrome marks a shared address like a foreign one; and Winnow needs an empty background script, or each share may wait for up to 5
seconds. Only a real phone can show whether Android installs a Winnow that is not on the internet. So that is tried after the second step, before the
rest is built. A throwaway page that is described like Winnow answers most of it even earlier, before the first step.

## Technical Context

**Language/Version**: C# 14 / .NET 10; TypeScript 5.9 and Vue 3.5; plain JavaScript for the extension (Manifest V3)

**Primary Dependencies**: no new ones at run time. For development `@types/chrome` (MIT), so that calls of the browser's functions are checked

**Storage**: nothing new, no migration. One cookie for at most 15 minutes, and one address in the extension's own storage

**Testing**: xUnit for `/add`; Vitest for the extension's rules; Playwright for .NET in three engines, and with the extension in Chromium. A real
phone, real Edge and the browser's own questions by hand

**Target Platform**: Chrome on Android; Edge and Chrome from version 127 on a computer. Winnow itself as before

**Project Type**: Web application: JSON API and single-page app in one deployable, and a browser extension that it hands out

**Performance Goals**: the owner knows within 3 seconds that a video was added (SC-003). The button gives up on Winnow after 10 seconds

**Constraints**: installing needs HTTPS. No access to YouTube or to all websites (SC-007). The content security policy stays as it is

**Scale/Scope**: one owner, one Winnow per browser; about 300 lines of extension

**LLM tasks**: none new. An added video is processed as before

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-checked after Phase 1 design.*

| Principle | Status | How the plan complies |
|---|---|---|
| I. Spec-Driven Development | ✅ | The spec was changed where the trials showed more (see below). Plan → tasks → implement |
| II. Simplicity & YAGNI (Single User) | ✅ with reasons | Still one app and one datastore. The extension is a second thing to hand out: see Complexity Tracking. No store, no tokens, nothing kept offline |
| III. Provider-Agnostic LLM Access | ✅ | Not touched |
| IV. Faithful Gists | ✅ | Not touched |
| V. Tested Core, Faked Models | ✅ with reasons | Each acceptance scenario gets a named test ([quickstart §2](./quickstart.md)). What only a person can press is listed in Complexity Tracking. No test needs YouTube |
| VI. Owner's Data, Owner's Secrets | ✅ | The extension keeps one address and no secret. `/add` answers without a session, but then does nothing except lead to the sign-in, as part of the login flow. The extension runs in the browser and uses its session, so the rule for programs without a browser (tokens) does not apply. The addresses of pages that are no videos are not sent. Nothing real is in the repository |
| Tech constraints: mobile-first | ✅ | The phone is the first story, and its message stands in the library page of a phone |
| Tech constraints: works over HTTP and behind any proxy | ✅ | The extension works over HTTP. Installing needs HTTPS because Android does, and the settings say so. What a proxy with its own login does is documented |
| Tech constraints: no details of a real deployment | ✅ | The address is entered by the owner. The extension's `key` is a public key made for this, and its private half was not kept |
| Tech constraints: long work does not block | ✅ | Adding only queues the video, as today |
| Tech constraints: LLM plans state tasks, no cost estimates | ✅ | None are used |

**Post-design re-check**: passes, with the two reasons in Complexity Tracking.

**Check of the finished feature (2026-12-30)**: passes, with the same two reasons. All 25 acceptance scenarios have a test with their number in its name.
No table, migration, field or endpoint of the API was added, and no package that Winnow runs with. Two addresses were: `/add` and the download of the
button. Nothing new is stored in the library, so what is kept stays exportable as before. The button keeps one address and no secret, which a test looks
at after a sign-in. No test needs YouTube. The examples are invented, or films under a free licence.

**Built differently from the plan**

- **Winnow offers its installation only on Android, and only from the settings** (FR-030, the owner's wish). The page holds back the browser's own offer.
  On a computer it takes the link to its description out of itself, so that Edge and Chrome do not take it for an app
  ([R3](./research.md#r3-installing-on-a-phone)).
- **The button brings the address of its Winnow** (FR-017, the owner's wish), in a file that the download fills in. The owner only agrees to it. The
  settings have no "Copy" for the address any more, because nobody has to enter it.
- **The button numbers its tries.** Several can be on their way while the small window is open, and an older answer must not look like the one to the last
  press. What nobody has seen outlasts the background script, which the browser stops when there is nothing to do.
- **The small window connects again** when the browser has stopped the background script behind it. Otherwise "Try again" did nothing.
- **Two sorts of test need the whole Chromium**, and not the light one of the others: those with the extension, and those that ask what keeps Winnow
  from being installed. The light one never names a reason.

**What planning changed in the spec**

- After a sign-in over plain HTTP, Winnow may ask for one press, because browsers then do not say who sent the video (FR-022,
  [R2](./research.md#r2-who-sent-it)).
- The address of an open page that is not a video is not sent to Winnow (FR-014).
- Two edge cases more: a proxy's login that loses what the phone shared, and two videos shared while signed out.

## Design in short

**`/add`** (`AddEndpoint.cs`): reads the shared text, finds the video in it, decides whether it is own or foreign, and answers with a redirect. The adding
is `SubmissionService`, as in the API. The table of all cases is in the [contract](./contracts/adding.md#who-sent-it).

**In the interface**: `arrived.ts` reads `added`, `ask` or `novideo` from the library's address once, hands it to the link field, and takes it out of the
address. `AddLink.vue` shows it. The page never adds anything because of an address.

**Installing**: five files in `ui/public/`, a line in `index.html`, and one call that registers the empty background script.

**The extension**: `background.js` does the adding and remembers what came of it until the small window asks. `winnow.js` has the rules and the
calls, without the browser's extension functions, so that Vitest can test it. The small window and the set-up page only show.

### One place for each rule

| Rule | Place |
|---|---|
| Which video is in a shared text | `src/Winnow.Core/Items/SharedText.cs`, with `YouTubeVideoId` |
| Whether a request is own or foreign, and the noted video | `src/Winnow.Web/Add/Sender.cs` |
| What follows from it | `src/Winnow.Web/Add/AddEndpoint.cs` |
| What a video link is, for the extension | `ui/extension/winnow.js`; the same list of examples as for `YouTubeVideoId` |
| What an answer of Winnow means to the extension | `ui/extension/winnow.js` |
| What is in the download | `ui/extension/`, all of it |

## Project Structure

### Documentation (this feature)

```text
specs/008-add-from-youtube/
├── spec.md
├── plan.md                        # This file
├── research.md                    # Decisions and trials
├── data-model.md                  # Shared text, noted video, address, states of a try
├── quickstart.md                  # The phone trial, tests, by hand
├── contracts/
│   ├── adding.md                  # /add, installing, messages, settings
│   └── browser-button.md          # The extension
├── checklists/
│   └── requirements.md
└── tasks.md                       # Made by /speckit-tasks
```

### Source Code (repository root)

```text
src/Winnow.Core/Items/SharedText.cs    # new
src/Winnow.Web/
├── Add/AddEndpoint.cs, Sender.cs      # new
├── Add/ButtonDownload.cs              # new: packs the embedded extension
├── Winnow.Web.csproj                  # Embeds ui/extension/
└── Program.cs                         # Two addresses
ui/
├── extension/                         # new: the browser button
├── public/                            # new: manifest.webmanifest, sw.js, three pictures
├── index.html, src/main.ts            # The manifest; registers sw.js
├── src/library/arrived.ts             # new
├── src/library/AddLink.vue            # Messages, link filled in
├── src/settings/AddingVideos.vue      # new; in SettingsPage.vue
├── tsconfig.json, vite.config.ts      # Checks the extension; /add and the download in development
└── tests/                             # arrived, extension
tests/
├── Fixtures/youtube-links.json        # new: the list of examples, for C# and JavaScript
├── Winnow.Core.Tests/Items/           # SharedText; YouTubeVideoId reads the list
├── Winnow.Web.Tests/Add/              # new
└── Winnow.E2E.Tests/Adding/           # new: arriving, foreign pages, the extension
Dockerfile                             # Copies ui/extension/ for the build
scripts/container-smoke-test.sh        # The new files and the download
```

**Structure Decision**: The extension is in `ui/`, because the tools there check, format and test it without settings of their own. It is not in
`ui/public/`, so that its pages are not served as pages of Winnow.

## Order of work

| Step | Content | Done when |
|---|---|---|
| 1. `/add` | Shared text, own or foreign, the noted video, in all modes; the messages in the library | Every row of the contract has a test, also with real foreign pages in three engines |
| 2. US1, the phone | Description, pictures, background script | Its scenarios pass in Chromium, and **the owner has done the [trial on the phone](./quickstart.md#1-the-trial-on-the-phone-before-the-rest-is-built)** |
| 3. US2, the button | `ui/extension/` with small window and right-click menu | Its scenarios pass with the extension in Chromium |
| 4. US3, sign-in | The way from the button through the sign-in and back; both ways with all modes | Its scenarios, SC-004 and SC-005 pass |
| 5. US4, set-up | The set-up page, the download, "Adding videos" in the settings | Its scenarios pass, and the owner has installed the button from it in Edge |
| 6. Finish | Accessibility, documents, notes in earlier specs, smoke test | [Quickstart](./quickstart.md) passes as a whole |

Step 3 does not depend on the trial and can go on while the owner does it. If the phone does not install Winnow, the files of step 2 are taken out again and
the spec is changed with the owner.

**Documents to change**: `docs/deployment.md` (HTTPS for the phone, what Google learns, a proxy with its own login, shared links in the logs),
`docs/releasing.md` (the extension's version), `docs/backlog.md` (sharing from a phone; tokens; a store), `README.md`; notes in 001 (FR-030), 004
(`contracts/ui.md`) and 007 (FR-028).

## Risks

| Risk | What we do |
|---|---|
| Android does not install a Winnow that Google cannot reach, or leaves it out of the share menu | Tried before the rest is built. The other stories do not depend on it |
| The phone says something else about where a share comes from | Winnow asks for one press. It never adds something foreign by mistake |
| Chrome changes how it marks a share | The same. It would be noticed as one press more |
| Edge does not open the small window by itself | A sign on the icon. Tried by hand in step 5 |
| The browser reminds the owner of the developer mode, or switches the extension off | Accepted for now (Clarifications). The way to a store stays open |
| YouTube puts something over the pictures in its lists | The button in the toolbar still works on the page of the video |
| The folder with the extension is deleted | The steps say to choose one that stays |

## Complexity Tracking

| What | Why it is needed | The simpler way, and why not |
|---|---|---|
| A second thing to hand out, the extension | Only an extension can add from YouTube's page without leaving it (US2) | A bookmark that opens `/add`: leaves the page, and cannot take a video from a list. Kept small: no build, no store, handed out by Winnow itself |
| `@types/chrome`, for development | Without it nothing checks the calls of the browser's functions | Writing the types down by hand: more to look after |
| An empty background script | Without one Chrome may wait up to 5 seconds before each share | Nothing: SC-003 would be missed |
| Not tested automatically: the browser's question for permission, the right to see the open page after a real press, Edge, Android | No test tool can press or run them here | They are by hand in the quickstart. What surrounds them is tested, with a copy of the extension that already has the permission |

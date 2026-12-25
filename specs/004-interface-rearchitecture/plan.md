# Implementation Plan: Interface Rearchitecture

**Branch**: `004-interface-rearchitecture` | **Date**: 2026-12-24 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/004-interface-rearchitecture/spec.md`

## Summary

All pages of the web interface are replaced by one single-page app in Vue 3, with today's features in the four layouts of the redesign. It uses only
the documented HTTP API, which gains what only today's pages know: live changes as data, the session, and three missing fields. ASP.NET serves the
built files from the same container. The sign-in pages stay on the server, in the new design. The Razor pages, their fragments and htmx are deleted.

The risky parts were built first as a throwaway prototype ([research.md](./research.md)): typed words during updates, saving in order, the four
layouts, keeping one's place, and reconnecting. 27 checks passed in the engines of Chrome, Firefox and Safari. The owner confirmed the framework
and the packages with these results.

## Technical Context

**Language/Version**: C# 14 / .NET 10 as before; TypeScript 5.9 and Vue 3.5 for the interface; Node 26 to build it, not to run it

**Primary Dependencies**: new in the page: `vue`, `vue-router` 5, `@tanstack/vue-query` 5. New for building and checking: `vite`,
`@vitejs/plugin-vue`, `typescript`, `vue-tsc`, `openapi-typescript`, `vitest`, `prettier`, `axe-core`
([research R2](./research.md#r2-packages)). Removed: htmx and its SSE extension

**Storage**: unchanged; no migration ([data-model.md](./data-model.md))

**Testing**: xUnit v3, WebApplicationFactory and Playwright for .NET as before, now in Chromium, Firefox and WebKit; Vitest for logic of the interface

**Target Platform**: Linux container on Docker Swarm, one replica. Browsers: current and previous major Safari, Chrome, Edge and Firefox

**Project Type**: Web application: JSON API and static single-page app in one deployable

**Performance Goals**: another gist readable within 1 s with 500 gists (SC-003; prototype: under 0.1 s); status within 2 s, and within 5 s after the
background (SC-006; prototype: under 2 s after the server is back); first open on a phone within 2 s at 10 Mbit/s (SC-007; prototype: 0.7 to 1.1 s)

**Constraints**: 360 px without scrolling sideways; WCAG 2.2 AA; text that is not saved is never sent or stored; nothing loaded from other servers
except YouTube's pictures; no address of the library changes

**Scale/Scope**: one owner; hundreds to low thousands of items; transcripts of up to about 5,000 lines; seven kinds of pages in four layouts

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-checked after Phase 1 design.*

| Principle | Status | How the plan complies |
|---|---|---|
| I. Spec-Driven Development | ✅ | Spec clarified, and corrected where planning showed something else: phones on their side, and which ways of opening a link can be noticed. Plan → tasks → implement. |
| II. Simplicity & YAGNI (Single User) | ✅ | Still one deployable, one datastore, no new service. Three packages in the page. Reka UI, VueUse and a store package are left out until something needs them. The second toolchain is in Complexity Tracking. No switch between old and new. |
| III. Provider-Agnostic LLM Access | ✅ | Not touched. |
| IV. Faithful Gists | ✅ | The interface shows what the API returns. Notes on missing parts, captions and language keep their place, and every time keeps its link to the source. |
| V. Tested Core, Faked Models | ✅ | Each acceptance scenario gets a named test, in three engines ([quickstart §2](./quickstart.md)). A test of an old page is deleted only when its successor exists. How the interface's coverage is measured is in Complexity Tracking. |
| VI. Owner's Data, Owner's Secrets | ✅ | Without a session not even the app's page is served. API answers are not kept by the browser. Typed text stays in memory. A content security policy keeps everything else out. Stored data and its export are unchanged. Tests and examples use invented gists. |
| Tech constraints: mobile-first | ✅ | The phone layout is built first, and tested at 360 px and on its side. |
| Tech constraints: Swarm, plain HTTP, any proxy | ✅ | Same container, port, health check and volume. The live stream has a new address, which the deployment guide names. |
| Tech constraints: long work does not block | ✅ | Progress over the live stream, for items and the check. |
| Tech constraints: LLM plans state tasks, no cost estimates | ✅ | The feature calls no model. |

**Post-design re-check**: still passes. No conflict that needs an exception. The entries in Complexity Tracking are additions that Principle II asks to
justify, not violations.

**Re-check of the finished feature (2026-12-25, T095)**: passes without exceptions.

| Principle | What was looked at |
|---|---|
| I | All tasks are done. Contracts, spec notes and documents say what was built; what was built differently from the design research is listed there |
| II | One container, one datastore, three packages in the page, as planned. No package was added while building |
| III | No call to a model was added or changed |
| IV | Every part of a gist, its notes and its links to the source are checked in every layout (SC-001) |
| V | Each of the 52 acceptance scenarios has a test of its number, and all pass in three engines. Every line in `src/` is covered or in Complexity Tracking. No test calls a model or the network |
| VI | An upgrade kept every value ([validation](./checklists/validation.md)). Without a session every address is refused (SC-011). Typed text is only in memory. No secret, real video or detail of a real deployment is in the changed files. API tokens stay deferred (spec, Assumptions) |
| Technical constraints | Usable at 360 px and on a phone's side (SC-002). The image test passes: not root, health check, data on the volume |

## Design in short

**The page and its data**: one app, one script file. It loads through a small wrapper around `fetch` that knows the token, the problem format and
the end of a session. TanStack Query keeps what was loaded and refreshes it.

**Following changes**: one stream per visible tab. `ready` means "read again what you show". `item` updates the row at once and has the open gist
read again. Silence for too long, or an error, starts it over.

**Typing**: a draft is separate from the data. Only Save sends it, only the owner discards it.

**Layouts**: one function decides, CSS arranges. The gist column, the list and the page each have one piece of code that may move their scroll
position.

**Room for the player**: the video's place is a box of fixed shape in the frame. The later player gets a host next to the routed pages, which is then
laid over that box and never moved in the document. Nothing of it is built now.

**One place for each rule** (in `ui/src/`, without components, so they are easy to test):

| Module | Responsibility |
|---|---|
| `api/client.ts` | Calls, token, problems, signed out |
| `api/live.ts` | The stream: open, watch, close, start over (research R6) |
| `api/library.ts` | Applying events and own changes to list and gist alike |
| `state/drafts.ts` | Drafts and their states (R7) |
| `state/leaving.ts` | The question before leaving (R7) |
| `state/rating.ts` | The rating to send: last saved plus the change, in order |
| `layout/layout.ts` | Which layout (R8) |
| `layout/place.ts` | Reading place and place in the list (R9) |
| `text/format.ts` | Times, languages, status and verdict words |

## Project Structure

### Documentation (this feature)

```text
specs/004-interface-rearchitecture/
├── spec.md
├── plan.md              # this file
├── research.md          # Phase 0: prototype and decisions
├── data-model.md        # Phase 1: state in the page
├── quickstart.md        # Phase 1
├── contracts/
│   ├── api.md           # changes to openapi.yaml, live events
│   └── ui.md            # replaces the page contracts of 001 and 003
├── checklists/              # requirements.md, and validation.md: what was gone through before the release
└── tasks.md             # Phase 2 (/speckit-tasks)
```

### Source Code (repository root)

```text
ui/                              # new: source of the interface
├── package.json, package-lock.json, .npmrc, tsconfig.json, vite.config.ts, index.html
├── public/css/                  # colour tokens (from docs/design), shared with the sign-in pages; their style
├── src/
│   ├── main.ts, App.vue, routes.ts
│   ├── api/, state/, layout/, text/
│   ├── parts/                   # small parts of our own: dialog, fold-out, button that saves, text field with draft
│   ├── library/, gist/, taste/  # pages and their parts
└── tests/                       # Vitest
src/
├── Winnow.Core/Taste/RatingService.cs        # changed: announces ratings and the watched mark
└── Winnow.Web/
    ├── Api/                     # changed: ItemsEndpoints, TasteEndpoints, Dtos, DtoMapper; + SessionEndpoints
    ├── Events/LiveEventsEndpoint.cs # new: data, one stream for items and check; EventsEndpoint.cs is deleted
    ├── Rendering/               # reduced to the loaders that the API uses, moved to Api/
    ├── Pages/Account/, Pages/Shared/_Layout.cshtml   # changed: new design, message after too many attempts
    ├── Auth/                    # changed: limit of attempts in the sign-in page; htmx answers removed
    ├── Shell.cs                 # new: the app's page for all other addresses, cache rules, security policy
    ├── Components/, Pages/Index, Pages/Items/, Pages/Taste/, Api/ItemFragmentEndpoints.cs   # deleted
    └── wwwroot/                 # built, no longer tracked
tests/
├── Winnow.E2E.Tests/            # three engines; tests of the seven stories
└── Winnow.Web.Tests/            # tests of old HTML replaced by API and browser tests
scripts/build-ui.sh              # new; run-tests.sh, lint.sh and container-smoke-test.sh changed
Dockerfile, .dockerignore, .gitignore     # Node stage before the .NET stage
.github/dependabot.yml           # new; workflows/checks.yml: Node, one job per engine
```

**Structure Decision**: The interface gets a folder of its own at the top, outside the .NET projects, so that neither build looks through the
other's files. The three .NET projects stay as they are.

## Order of work

All on one branch, merged once (research R17). Until step 2 the old pages work and all tests pass.

| Step | Content | Done when |
|---|---|---|
| 1. API | `openapi.yaml`, session, live events, the three fields, announcing ratings. Rules that tests check on old pages are checked through the API | All tests pass; the old pages still work |
| 2. Frame | `ui/`, build script, Node stage, checks, three engines; the app's page, cache rules and policy; loading, live changes, bar and layouts. Old pages are deleted here | The empty app opens in all layouts and engines, and from the image |
| 3. US1 and US2 | Library and gist to read; submitting, statuses, retry, rating, watched, suggest again, deleting; list beside gist, strip | Their tests pass in three engines |
| 4. US3 | Drafts, questions, failures, reconnecting, places | Their tests pass, SC-004 among them |
| 5. US4 | Sign-in pages, signing out, end of a session | Tests in all three modes |
| 6. US5 | Taste page, ratings, check | Their tests pass |
| 7. US6 and US7 | Keyboard, names, messages, accessibility check; FR-002 through the API alone | SC-008 and SC-010 |
| 8. Finish | Every entry of FR-002 in every layout; upgrade from 0.2.1; speed; documents; release notes | [Quickstart](./quickstart.md) passes as a whole |

Before step 2 deletes anything, the task list names a successor for every test of an old page.

**Documents to change**: README (tests, "How it is built", Node for building, JavaScript needed); `docs/configuration.md` and `docs/deployment.md`,
with the Traefik example (address of the stream); `docs/releasing.md` (npm updates); the contracts of 001 and 003 (replaced by
[ui.md](./contracts/ui.md)); 002 contracts for image and workflows; `docs/design/interface-redesign` (the two new colours); `docs/backlog.md`.

**Release notes**: JavaScript is needed; words of a reason are saved with a button; `/events` and `/taste/export` are gone; a proxy rule for
`/events` has to name `/api/v1/events`.

## Risks

| Risk | What we do |
|---|---|
| Something small from the old pages is forgotten | FR-002 is a checklist with a test for each entry and layout; old tests need a named successor |
| Real iPhones behave differently from WebKit on Linux | The connection does not rely on error events; the owner reports what they notice, and it is fixed afterwards (spec) |
| Tests of layout and scrolling fail now and then | Wait for a state, never for a time; the prototype's checks were repeated under load, which found two faults |
| A package turns out to be harmful | Locked versions, 7 days' delay, no install scripts, few packages in the page, content security policy |
| A proxy holds back the stream at its new address | Same headers as today; named in the release notes and the deployment guide |
| Browser tests take three times as long | One job per engine, side by side |
| The interface and the API drift apart | Types come from the contract at each check, and the contract is tested against the app |

## Complexity Tracking

| Addition | Why needed | Simpler alternative rejected because |
|---|---|---|
| Node and npm as a second toolchain, only for building | The owner decided on a Vue app; its files have to be built | Vue without a build: no type check against the API, no single-file components, slower first page |
| Three packages in the page, eight for building and checking | Router and data loading are where the hard faults are (order, races, back and forward) | Writing them ourselves: more code and more faults. Each package that was not needed is left out (R2) |
| No line-coverage figure for `ui/` | Playwright for .NET cannot measure it. Instead: every scenario and every entry of FR-002 has a browser test, and the modules above have unit tests | A second browser test program in JavaScript, only for the figure |
| Own code for the reading place | The page and the columns scroll differently, and browsers lose the place (R9). The owner tried it and wants it | Leaving it to the browser: loses the place on small tablets and in narrow windows |
| Watchdog for the live stream | Reported fault on iPhones: a dead connection looks open (R6) | Relying on error events: the page would show old statuses without a sign |

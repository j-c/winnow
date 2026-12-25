# Quickstart & Validation: Interface Rearchitecture

How to check that feature 004 works. Set-up, local run and authentication are as in the [quickstart of spec 001](../001-youtube-gist/quickstart.md).
Shapes and states are in [contracts/](./contracts/) and [data-model.md](./data-model.md).

## 1. What you need in addition

- Node 26 with npm 11.10 or newer, only to build and check the interface
- Playwright's Chromium, Firefox and WebKit for the browser tests

```bash
scripts/build-ui.sh                        # installs the locked packages and builds ui/ into src/Winnow.Web/wwwroot
dotnet build Winnow.sln
pwsh tests/Winnow.E2E.Tests/bin/Debug/net10.0/playwright.ps1 install --with-deps chromium firefox webkit
dotnet run --project src/Winnow.Web        # Winnow with the built interface
```

To work on the interface, run `npm run dev` in `ui/` next to the app: it shows changes at once and passes API calls on.

## 2. Automated tests (no network, no live model)

```bash
scripts/run-tests.sh                                                   # everything, all three engines; nothing may be skipped
WINNOW_BROWSERS=webkit dotnet test --project tests/Winnow.E2E.Tests    # one engine
npm test --prefix ui                                                   # logic of the interface
scripts/lint.sh                                                        # formatting and types, .NET and interface
scripts/container-smoke-test.sh                                        # the image: also that it serves the interface
```

Every acceptance scenario has a test named after its story and number. These must be among them, because a mistake would be hard to notice:

| Test | Requirement |
|---|---|
| Words, focus and cursor survive an update, a tap, a change of layout and a failed save; no request contains them before Save | SC-004, FR-025 |
| Every way of leaving asks when text is unsaved, and none when nothing is | FR-025b |
| Nothing typed is in the browser's storage | FR-025 |
| Two quick taps are saved in order; an old answer does not undo a newer update | Edge case |
| A server that goes silent without closing the stream is noticed, and what happened meanwhile is shown | FR-023, SC-006 |
| The same key point stays on top through all layouts, in each engine | FR-014 |
| Phones of two sizes keep the phone layout on their side; tablets do not get it | FR-010 |
| A new item on top moves neither the list nor the library while something further down is read | Edge case |
| Ten gists in a row in a library of 500: each readable within 1 second, no tab opened, the list has not moved | SC-003 |
| Without a session, every address that shows or changes data is refused, in both modes | SC-011 |
| After signing out, going back shows no gist | US4-S5 |
| No request leaves for another host than Winnow and `ytimg.com`; the policy header is on every page | FR-007 |
| No old page, script or address is left | FR-001 |
| No component writes raw HTML (`v-html`, `innerHTML`) | Research R2 |
| Accessibility check without a violation on every page and state, light and dark | SC-008 |
| Every entry of FR-002 through the API alone | SC-010 |

## 3. Upgrade from 0.2.1

| Do | Expect |
|---|---|
| Start 0.2.1 with an invented library: finished, partial, failed and rated gists, a deleted rated one, an own description, a finished check | |
| Stop it and start the new image on the same volume | No migration runs |
| Compare through the API before and after | The same gists, ratings, transcripts, description and check (SC-009) |
| Open the addresses of FR-005 | Each shows the same thing as before |

These steps are gone through once before the release (task T094). In addition, an automated test fills a database at the last migration of 0.2.1
with SQL, for SQLite and PostgreSQL, and checks that nothing has to be migrated and nothing is lost (T088).

## 4. Optional: with your own eyes

Nobody has to do this before the release (SC-012). It covers what the tests cannot see.

| # | Do | Expect |
|---|---|---|
| 1 | On a real iPhone, leave a gist open while a new one is being written, lock the phone for ten minutes, come back | The current state within 5 seconds |
| 2 | Turn a phone and a tablet while reading and while typing | The same key point, the same words |
| 3 | Tap a time on a phone with the YouTube app | The app opens at that time, and "I watched it" is on |
| 4 | Read and rate a gist with VoiceOver or NVDA | Names, headings and messages make sense |
| 5 | Behind your proxy, watch a gist being written | The status changes without delay; nothing is held back by the proxy |

# Research: Interface Rearchitecture

**Feature**: [spec.md](./spec.md) | **Plan**: [plan.md](./plan.md) | **Date**: 2026-12-24

Most decisions rest on a throwaway prototype: a small app with the four layouts, a made-up library of 500 gists and a transcript of 5,400 lines
(six hours), against a fake server. **27 checks passed in the engines of Chrome, Firefox and Safari**, in one run with the packages chosen below.
The Safari engine is Playwright's WebKit on Linux, not a real iPhone or iPad.

## R1. Framework

**Decision**: Vue 3, as a single-page app. Confirmed by the owner on 2026-12-24 with the results below.

**Rationale**: The prototype did everything that the spec asks of a framework, with no compromise on a requirement.

| The same basic page with router and data loading | Vue | Svelte | React |
|---|---|---|---|
| Size, compressed | 45 kB | 28 kB | 109 kB |
| Installed packages, build tools included | 85 (42 with Router 4) | 41 | 24 |

The smaller Svelte page saves about 15 ms at 10 Mbit/s. Only this basic page was built in Svelte and React, so nothing here says that they would do
worse. The difficulties that came up (R6, R9, R10) are the browsers' own and would be the same in all three.

**Alternatives considered**: Svelte and React, as above. Keeping Razor Pages with htmx: ruled out by the owner, because the later features (player,
following the key point) need an interface that stays in place. Vue 3.6 with Vapor mode: still a release candidate.

## R2. Packages

**Decision**:

| Package | For | In the page? |
|---|---|---|
| `vue` 3.5 | The interface | yes |
| `vue-router` 5.7 | Addresses, back and forward | yes |
| `@tanstack/vue-query` 5 | Loading, keeping and refreshing data; saving in order | yes |
| `vite` 8, `@vitejs/plugin-vue` 6 | Build | no |
| `typescript` 5.9, `vue-tsc` 3 | Type check (R3) | no |
| `openapi-typescript` 7 | Types from `openapi.yaml` | no |
| `vitest` | Tests of logic without a browser | no |
| `prettier` | Formatting | no |
| `axe-core` | Accessibility check in the browser tests | no |

Not used: **Reka UI**, **VueUse**, Pinia, Nuxt, an icon or style package, ESLint.

**Rationale**:
- *Router 5* is stable since January 2026, and its migration guide names no breaking change from 4. Its 43 extra packages serve routing by files,
  which is not used. None of their code reaches the page. Version 4 has had one release in 2026.
- *Reka UI* has parts for many kinds of controls, but today's features need only dialogs and fold-outs, which browsers have built in (R10). It
  would add about 16 kB and 18 packages. It becomes worth it with search, filters or settings, and brings VueUse with it.
- *VueUse*: three or four helpers of a few lines each. Its live connection helper reconnects only after an error event, which is not enough (R6).
- *ESLint*: the type check and the tests find what matters here. The one rule that protects the owner, no raw HTML from data (`v-html`), is a
  test instead.

**Alternatives considered**: `openapi-fetch` or a generated client instead of a small `fetch` wrapper: the wrapper also has to handle the token
and the end of a session (R13), so a client would not replace it.

## R3. TypeScript 5.9

**Decision**: Stay on 5.9 and generate the types from the contract at check time, without committing them.

**Rationale**: With TypeScript 7.0, `vue-tsc` 3.4 fails to start (tried). `openapi-typescript` 7 accepts only 5.x; 6.0 works with an override. 5.9
needs no override. Types are removed by the build, so the container build needs neither the contract nor the type check.

## R4. Holding back npm updates

**Decision**: Settings only.

| Setting | Where | Effect |
|---|---|---|
| `package-lock.json` with `npm ci` | `ui/` | Every build installs exactly the same packages |
| `min-release-age=7` | `ui/.npmrc` | npm chooses only versions that are at least 7 days old. Tried: it did |
| `ignore-scripts=true` | `ui/.npmrc` | No package runs code while it is installed. Tried: the build works without |
| `cooldown: default-days: 7`, monthly | `.github/dependabot.yml` | Pull requests for newer versions, after the same 7 days |

**Rationale**: npm knows the first setting since 11.10, and Node 26's image has 11.21. GitHub documents that the
[cooldown](https://docs.github.com/en/code-security/reference/supply-chain-security/dependabot-options-reference) holds for version updates and not for
security updates, which come at once.

**Watch out**:
- No Dependabot group with a wildcard: one report says that such a group skips the cooldown.
- A security fix that is younger than 7 days may be refused by npm. Then name the package in `min-release-age-exclude` and remove it later. How
  Dependabot itself reacts to the npm setting is not documented.

## R5. Live changes as data

**Decision**: `GET /api/v1/events` replaces `/events`. It sends data as server-sent events, for items and the check on one stream. It sends no
snapshot: a client reads what it shows each time the stream says `ready`. Details: [contracts/api.md](./contracts/api.md#live-changes).

**Rationale**: The server subscribes to changes before it sends `ready`, so nothing falls between reading and following. A client that lost the
connection does the same as a new one, which leaves one path to test. .NET 10 has this built in (`TypedResults.ServerSentEvents`), and a trial
showed the data's schema in the OpenAPI document.

Changes to a rating or the watched mark are now also announced. Saving a rating replaces all of it, so a second window that still shows an older
one could otherwise overwrite words with its next tap.

**Alternatives considered**: WebSockets (a second protocol, with nothing to send upwards); replaying missed events by number (needs a store of
events); polling (excluded by FR-022).

## R6. Keeping the connection

**Decision**: One stream for each visible tab. The page closes it when it is hidden, opens it again when it is shown, retries after an error, and
starts over when it has heard nothing for two and a half heartbeats. For that the heartbeat is an event (`alive`) and not a comment, which scripts
cannot see.

**Rationale**:
- After an answer such as 502 from a proxy the browser gives up. In the prototype the page reconnected by itself, within 2 seconds after the
  server was back.
- Since iOS 18 there are reports (WebKit bug 282526) that a connection lost in the background still looks open and reports no error. The missing
  heartbeat shows it.
- Browsers allow six connections to a server over HTTP/1.1. Hidden tabs without a stream leave them free.

**Not proven**: the iOS fault could not be reproduced here. The watchdog is tested with a server that goes silent.

## R7. Saving, and words that are not saved

**Decision**:
- A tap is saved at once, one request after another for each gist. It sends the rating as it was **last saved**, plus the tap, and never what is in
  the text field.
- Typed words live in memory only, apart from the data, by field. An update changes the data and not the draft. Nothing goes to the browser's
  storage.
- The router asks before each change of address while a draft exists. The browser's own question covers closing and reloading.
- A button shows what is saved, and "Saving…" while it is not yet.
- Requests ignore the browser's idea of being online (`networkMode: 'always'`).

**Rationale**: Checked in the prototype in all three engines: words, focus and cursor survive an update; two quick taps arrive in order and
without the words; a failed save keeps them; Back asks, and staying keeps address and words. By default TanStack Query holds requests back while
the browser is offline and sends them later. That would save something after the owner was told that it had failed, and a home network without
internet may count as offline.

## R8. Layouts

**Decision**: One arrangement of the same elements, chosen by one function: a **phone** when the shorter side of the *screen* is under 600 px;
otherwise by the width of the window (768, 1280, 2400). CSS follows an attribute on the page. On a phone the page scrolls; otherwise each column does.

**Rationale**: Width alone cannot tell a phone from a tablet. The largest iPhone is 956 px wide on its side, an upright iPad 820. The height of the
window cannot either, because a keyboard can shrink it. The rule was right for five sizes of phones and tablets, upright and sideways, in all three
engines. A small tablet of 744 px gets the phone layout upright, as FR-010 says. The page follows the changes of media queries for these limits
and not the event `resize`: some browsers know the new size of the screen only a moment after that of the window.

The later player gets one host outside the routed pages that only moves by CSS. An embedded page in that place was loaded once and stayed through
gists, layouts and pages, in all three engines. This feature does not build the host, only the place for it.
*[Spec 006](../006-video-player/research.md) found a simpler way (its R4): the player stands in the video's place itself, which only styles move.*

**Alternatives considered**: media queries in CSS plus the same limits in the script: two places that can disagree at the boundary.

## R9. Reading place and place in the list

**Decision**: Winnow keeps the place itself, with one owner for each scroll position.
- *Gist*: remember the first block on the screen. When the width of the column or the layout changes, put it back, and look again until it has
  stayed for two frames. At the top one look is enough: holding the top for longer threw back whoever scrolled right after opening (WebKit).
- *The field that is typed in* counts more than the block at the edge. In a lower window it is brought up as far as needed to be seen.
- *Heights that change while one scrolls*: a scroll moves a block just as far as one scrolls. What is more than that is taken back, because
  WebKit lets a row that leaves the screen fall back to its estimated height, and reports the scroll before the change of size.
- *List*: when a new item comes in at the top, move the list by its height. The browser's own correction is switched off there.
- *Library on a phone*: remember the position while a gist is open.

**Rationale**: Without this, the change between a page that scrolls and a column that scrolls loses the place completely, by 3.5 screens in the
example. First versions that relied on window events passed in Chrome and failed in Firefox and WebKit, because scroll events come before the
change of layout there. Watching the size of the column and waiting for calm passed 12 of 12 times in WebKit under load. The owner tried both
ways and wants it kept. Since phones keep their layout (R8), it matters for small tablets, split screens and narrow windows.

## R10. Dialogs and fold-outs

**Decision**: The browser's `<dialog>` and buttons with `aria-expanded`, in one component of our own for all questions and the opened strip.

**Rationale**: In all three engines the focus goes in, stays in, and returns after Escape, and an open question survives a change of layout. The
dialog has to be closed before it is removed, or the focus is lost.

## R11. Long lists and transcripts

**Decision**: Show the gist first, then the transcript in portions of 400 lines, one per frame. No virtual list. Lines and rows outside the screen
are skipped by the browser (`content-visibility`).

**Rationale**: With six hours of video, drawing all lines at once held up the next gist for up to 1.2 s in WebKit. In portions it is readable after
less than 0.1 s in all engines, and the transcript is complete within a second. The page keeps all lines, so the browser's own search finds them.

## R12. Build, serving and updates

**Decision**:
- The source is in `ui/`, built into `src/Winnow.Web/wwwroot/`, which is no longer tracked. The Dockerfile gets a Node stage before the .NET one.
- ASP.NET serves the files as today. Files with a hash in their name may be kept for a year; everything else is asked for each time (`no-cache`).
- Every address that is not a file or part of the API answers with the same page. Unknown addresses under `/api` and missing files stay 404.
- One script file, not split.
- The build writes the licences of the packages in the page into `licenses.txt`, which is in the image. All of them are MIT. Tried: it works.
- The stream's `ready` event carries a value that changes with the interface. If it changed, the next change of address loads the page again.

**Rationale**: Tried with ASP.NET Core 10. One file means that a page that stays open never asks for a part that the new version no longer has.
On a simulated phone (10 Mbit/s, 50 ms delay, processor six times slower) the library was usable after 0.7 to 1.1 s without compression. SC-007
allows 2 s.

**Alternatives considered**: `MapStaticAssets` compresses at publish (143 to 45 kB) but needs the interface before every .NET build, does not
recognise Vite's names for long caching, and saves about 0.1 s.

## R13. Sign-in and sessions

**Decision**: The sign-in pages stay server pages, in the new design. The app's page needs a session like any other address, so today's redirect
to the sign-in and back keeps working. `GET /api/v1/session` tells whether there is a session and gives the token for changes.

- **401** while in use: go to the sign-in when nothing is unsaved. Otherwise a message with a link that opens the sign-in in a new tab. After that
  the page goes on, with a new token.
- **Sign out**: ask about unsaved text, empty the page and its data, then post the form. So going back shows no gist.
- **Too many attempts**: the limit moves from the middleware into the sign-in page, which can then say so. Same limit, still status 429.

**Rationale**: Without a session not even the app's empty page is needed, so the first page is already the right one, and the open redirect checks and
the provider's flow stay as they are and as they are tested.

**Alternatives considered**: sign-in inside the app: it would rebuild a tested part for no gain, and a provider's sign-in leaves the page anyway.

## R14. Nothing from elsewhere

**Decision**: A content security policy that allows scripts, styles and connections only from Winnow itself, and pictures also from `ytimg.com`.
It allows showing Winnow in a frame only to Winnow itself.

**Rationale**: It makes the browser enforce FR-007, and it is a second lock against text in a title or caption being run as code. The rule on
frames keeps what today's pages have: they carry `X-Frame-Options: SAMEORIGIN`, because each of them asks for a token (checked on 0.2.1). The new
page asks for its token through the API, so it would have lost that protection. There is no rule for form targets, because it would block a
provider's sign-out. *Since [spec 006](../006-video-player/spec.md) the policy also allows frames from YouTube's player, and no scripts from it.*

## R15. Colours that the scheme lacks

**Decision**: Two additions to the Highlighter tokens.

| Token | Light | Dark | Contrast on page, surface and marker |
|---|---|---|---|
| `--wn-danger`: failures, deleting | `#b0182f` | `#ff8a93` | 6.7, 7.0, 6.3 light; 8.4, 7.6, 5.6 dark |
| `--wn-field-line`: edges of fields and buttons | `#767676` | `#8a8a8a` | 4.4, 4.5, 4.1 light; 5.5, 5.0, 3.7 dark |

**Rationale**: WCAG asks for 4.5 for text and 3 for the edges of controls. The scheme's line colour (1.2 to 1.4) is only for dividers. Failures
always have words, so the red does not have to be told from Skim's orange by itself.

## R16. Tests

**Decision**:
- **Browser tests** stay in C# with Playwright, against the real app with fakes. Each story's tests run in all three engines. GitHub runs the
  engines side by side as three jobs.
- **Logic without a browser** (drafts, connection, order of saving, list updates, times) in Vitest, without a simulated browser.
- **Accessibility**: `axe-core` on every page and state, in light and dark.
- Tests that check today's HTML are replaced one by one: rules by API tests, behaviour by browser tests. Nothing is deleted before its successor
  is named.

**Rationale**: The C# tests start the app with its fakes and clock already. A second test program in JavaScript would need a way to control
those from outside. The 32 browser tests of today take 1 min 43 s in Chromium.

**Notes**: Firefox has no phone emulation in Playwright, so there the test sets the sizes of screen and window only.
Its page crashes when `ariaLabelledByElements` was read, as axe does since 4.13, and Playwright then looks for a label. The accessibility
tests take that property away first. Winnow does not use it.

Whenever an expectation is not met at one look, Playwright 1.65 writes down the whole page for its message. With a long transcript that forces a
layout for every line out of sight, and Chromium stands still for 5 to 8 seconds. It looked like a layout that got stuck. Tests with a long
transcript therefore wait by counting or with a function in the page.

**Alternatives considered**: line coverage for the interface: Playwright for .NET does not offer it. The list of FR-002 is the measure instead
(plan, Complexity Tracking).

## R17. Getting it to `main`

**Decision**: One branch and one pull request for the whole feature, as for spec 003.

**Rationale**: Every merge to `main` is published as `latest`. FR-001 allows neither a half-finished interface nor a switch between two.

## What was not tried

| Open | When it is settled |
|---|---|
| A real iPhone, iPad or Android phone | In use, after the release (spec, Assumptions) |
| The real YouTube player | In its own spec |
| Signing in with the new page | Automated tests of US4 |
| Accessibility check | Automated tests of US6 |
| The Node stage in the image | First build task |

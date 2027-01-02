# Implementation Plan: Be Told When a Gist Is Ready

**Branch**: `claude/sharp-planck-6kiqca` | **Date**: 2027-01-02 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/011-video-notifications/spec.md`

## Summary

When a gist is ready or given up, the worker leaves a note. A second worker makes one short message of it, encrypts it for each device, and hands it to
the push service of that browser. On the device the background script, which is empty today, shows it. When it is pressed, the script gives Winnow 3
seconds to answer, and otherwise shows a page that is kept on the device.

Winnow only calls out. So it needs no public address, no new configuration and no new package.

What was uncertain was tried or read first ([research.md](./research.md)). It changed the design in four places: a notification has no picture, because
one from a silent address holds it back; the script is bypassed for everything else, so that sharing stays fast; Winnow notes itself whether a message
had left, because .NET does not tell; and Safari also gets a notification while Winnow shows the result. What only a real phone can show is tried after the
third step, before the rest is built.

## Technical Context

**Language/Version**: C# 14 / .NET 10; TypeScript 5.9 and Vue 3.5; plain JavaScript for the background script and the message page

**Primary Dependencies**: no new ones

**Storage**: one table, with a migration each for SQLite and PostgreSQL. One key: computed from the session key's secret, or a file beside the session key

**Testing**: xUnit; Vitest; Playwright for .NET in three engines, and in the whole Chromium where a message is delivered. A real push service, a phone
and Safari by hand

**Target Platform**: Chrome on Android and Chrome, Edge and Firefox on a computer. iPhone and iPad untried. Winnow itself as before, with a way out to
four hosts

**Project Type**: Web application: JSON API and single-page app in one deployable

**Performance Goals**: 19 of 20 within 10 seconds (SC-001); the message within 5 seconds of the press (SC-004); sharing as fast as before (SC-007)

**Constraints**: needs https on the device's side. A message at most 2744 bytes (Firefox on Android). The content security policy stays as it is

**Scale/Scope**: one owner, a handful of devices, a few messages a day

**LLM tasks**: none new, and none are changed

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-checked after Phase 1 design.*

| Principle | Status | How the plan complies |
|---|---|---|
| I. Spec-Driven Development | ✅ | The spec was changed where the trials showed more (see below). Plan → tasks → implement |
| II. Simplicity & YAGNI (Single User) | ✅ with reasons | No package, no configuration, no stored queue, no names of devices, no choice of videos. The script and what it keeps are in Complexity Tracking |
| III. Provider-Agnostic LLM Access | ✅ | Not touched |
| IV. Faithful Gists | ✅ | The verdict is called a suggestion, with the mark of a close call. A failed reprocessing does not claim that there is no gist |
| V. Tested Core, Faked Models | ✅ with reasons | Each acceptance scenario has a named test ([quickstart §2](./quickstart.md)). None calls a push service. What only a person can press is in Complexity Tracking |
| VI. Owner's Data, Owner's Secrets | ✅ | Off until turned on, for each device. Encrypted for that device. Carries the item, the title, ready or not, and the verdict without its reason. Addresses and keys of devices are in no log, answer or export. Winnow's key comes from a secret file or stays on the data volume. Everything stored before stays exportable |
| Tech constraints: mobile-first | ✅ | The phone is the first story and is tried first. Section and message from 320 px |
| Tech constraints: long work does not block | ✅ | The worker that makes gists leaves a note and goes on |
| Tech constraints: works over HTTP and behind any proxy | ✅ | Browsers allow notifications only with https, and the section says so. Everything else works over HTTP as before |
| Tech constraints: no details of a real deployment | ✅ | Examples use `winnow.example.com`. The contact for push services is the project's public address |
| Tech constraints: LLM plans state tasks, no cost estimates | ✅ | None are used |

**Post-design re-check**: passes, with the reasons in Complexity Tracking.

**What planning changed in the spec**

- A failed reprocessing says that the gist could not be made again, because the old one stays (FR-003, User Story 1, scenario 7).
- If Winnow cannot know whether a message arrived, it does not send it again (FR-004).
- What is still waiting for a push service is lost when Winnow is restarted (edge case).
- In Safari a notification comes also while Winnow shows the result, because Safari otherwise takes the permission away (FR-005).
- FR-020 is about what Winnow sends. Chrome itself tells Google the address of a website for which notifications are turned on
  ([R11](./research.md#r11-what-the-makers-of-browsers-learn)).

**What the analysis changed in the spec**, after the tasks were written

- A notification is kept back only where Winnow is in view and shows that result, and not wherever a window is open (FR-005, User Story 1, scenario 6).
  The message "Winnow cannot be reached" would otherwise have swallowed the next notification.
- The settings say when they cannot find out, and when turning off failed (FR-010). Signing out turns notifications off only once the owner leaves (FR-013).
- The notification carries which video it is on YouTube (FR-003, FR-017). FR-020 and SC-006 name the first notification, and SC-007 has a number.
- The Home Screen of an iPhone is an exception to 008 FR-030.

## Design in short

**Telling** (`Winnow.Core/Notifications`): the four places where an item is finished for good call `INotifier.Tell(item, outcome)`, after it was stored.
That only puts a note into a list in memory. The live events stay as they are: they only say "read this again", and may drop some.

**Sending** (`Winnow.Infrastructure/Notifications`): `NotificationSender`, a background service, takes the notes. Without a device it does nothing.
Otherwise it reads the item, its suggestion and rating, has `NotificationText` write the message, and sends it to each device by itself, with the rules
of the [contract](./contracts/push-services.md#answers). `PushClient` makes one call and says what came of it. `PushEncryption` and `PushKey` are the
standards and the key.

**The API** (`NotificationEndpoints.cs`): three addresses in four operations ([contract](./contracts/api.md)). Turning on sends the first notification
with the same `PushClient`.

**On the device**: `ui/public/sw.js` shows, asks a window in view whether it shows the result, and handles the press and the marked address.
`unreached.html` is the message. `notifications.ts` subscribes, keeps up with the server at each start, and cleans up. `Notifications.vue` is the section.
`main.ts` answers the script and takes the mark out of the address.

### One place for each rule

| Rule | Place |
|---|---|
| When a device is told | The four calls in `ItemProcessor.cs` and `Reprocessor.cs` |
| What a notification says | `src/Winnow.Core/Notifications/NotificationText.cs` |
| Which addresses are push services | `src/Winnow.Core/Notifications/PushServices.cs` |
| What follows from an answer, and when to try again | `src/Winnow.Core/Notifications/SendingPolicy.cs` |
| Encryption and signature | `src/Winnow.Infrastructure/Notifications/PushEncryption.cs`, `PushKey.cs` |
| Whether it is shown, and where a press leads | `ui/public/sw.js` |
| Whether a page shows the result | `ui/src/state/notifications.ts` |
| What is possible on this device, and its state | `ui/src/state/notifications.ts` |

## Project Structure

### Documentation (this feature)

```text
specs/011-video-notifications/
├── spec.md
├── plan.md                        # This file
├── research.md                    # Decisions and trials
├── data-model.md                  # Device, key, notification, what the device keeps
├── quickstart.md                  # The phone trial, tests, by hand
├── contracts/
│   ├── api.md                     # Turning on and off
│   ├── push-services.md           # What leaves Winnow, and what follows from an answer
│   └── interface.md               # The section, the notification, the press, the message
├── checklists/
│   └── requirements.md
└── tasks.md                       # Made by /speckit-tasks
```

### Source Code (repository root)

```text
src/Winnow.Core/
├── Notifications/                 # new: INotifier, NotificationText, PushServices, SendingPolicy, NotifiedDevice, its store's interface
└── Items/ItemProcessor.cs, Reprocessor.cs     # Two calls each
src/Winnow.Infrastructure/
├── Notifications/                 # new: NotificationSender, PushClient, PushEncryption, PushKey, the store
├── Persistence/                   # One table, two migrations
└── InfrastructureServiceCollectionExtensions.cs
src/Winnow.Web/
├── Api/NotificationEndpoints.cs   # new
├── Api/Problems.cs                # Three codes
└── Auth/DataProtectionSetup.cs    # Gives the secret to PushKey, too
ui/
├── public/sw.js                   # No longer empty
├── public/unreached.html, unreached.js        # new
├── src/state/notifications.ts     # new
├── src/settings/Notifications.vue # new; in SystemSettings.vue, and in the summary in groups.ts
├── src/state/session.ts           # Off before signing out
├── src/state/installing.ts        # Keeps the description on iPhone and iPad
├── src/main.ts
├── tsconfig.json, tsconfig.worker.json, package.json    # The types of public/ are checked too
└── tests/                         # notifications, sw, unreached, installing
tests/
├── Winnow.Core.Tests/Notifications/, Winnow.Infrastructure.Tests/Notifications/, Winnow.Web.Tests/Notifications/
├── Winnow.E2E.Tests/Notifications/
├── Winnow.E2E.Tests/Interface/DocumentedRequests.cs    # Two more files
├── Winnow.Web.Tests/Add/InstallingTests.cs             # "The script does nothing" becomes "does nothing for other addresses"
└── Winnow.Core.Tests/RepoHygieneTests.cs               # Files may name the four push services
```

**Structure Decision**: as in specs 004 to 010. No new project.

## Order of work

| Step | Content | Done when |
|---|---|---|
| 1 | Encryption, key, list of push services, one call and its outcome | The example of the standard and all rows of the contract are green |
| 2 | Table, API, the sender, the four calls | An invented device gets and decrypts the right message for each end of a video |
| 3 | Background script with the press and the open window, the message page, and the section with "Turn on" and "Turn off" | User Stories 1 and 3 are complete in Chromium |
| **Trial** | **The owner, on a real phone** ([quickstart §1](./quickstart.md#1-the-trial-on-the-phone-before-the-rest-is-built)) | **Rows 1 to 9 are as expected, or the plan is changed** |
| 4 | Every state of the section, keeping up at each start, iPhone and iPad | User Story 2 is complete |
| 5 | The other devices, sign-out | User Story 4 is complete |
| 6 | Accessibility, documentation, notes in earlier specs | [Quickstart §2](./quickstart.md#2-automated-tests-no-network-no-push-service) is green, §3 is done |

The open window belongs before the trial: a phone freezes windows in the background, and what then happens to the 5 seconds only a phone can show.

## Documents to change

| Document | What |
|---|---|
| `docs/deployment.md` | A section on notifications: https, how a Winnow in a private network gets a certificate that devices trust (a public one by way of DNS needs no open port), the four hosts, what the makers of browsers learn, and that a new session key turns notifications off |
| `docs/configuration.md` | `Winnow:DataDirectory` and `DataProtection:Key` also concern the key for push services |
| `README.md` | One line under what Winnow does |
| `docs/backlog.md` | "Next" goes on to the spec on settings without https |
| `specs/001-youtube-gist/contracts/openapi.yaml`, `data-model.md` | The operations and codes; the table |
| `specs/008-add-from-youtube/research.md` R4, `contracts/adding.md` | The script is not empty any more, and why sharing stays fast. The description as an app stays on iPhone and iPad. `spec.md` FR-030 has its note already |
| `specs/010-settings-redesign/contracts/settings.md` | A preference of a device that the server has to know too |

## Risks

| Risk | What is done |
|---|---|
| A phone delays messages while it sleeps | Urgent messages; row 4 of the trial. If it stays so, SC-001 has to be weakened, because Winnow has no other way |
| The browser takes too long to open, so that 5 seconds are not kept | Row 5. The 3 seconds can be shortened, at the price of more false alarms with a slow VPN |
| A maker changes the host of its push service | Notifications stop there, and the log says "unknown push service". A new version of Winnow is needed |
| A mistake in the script stays on devices | It handles marked addresses only, so Winnow itself can always be opened. Browsers look for a new script at the latest after a day |
| Somebody with access to an unprotected Winnow (`none`) turns on their own device | They see the whole library anyway. The number of other devices shows it, and one press ends it |

## Complexity Tracking

| What | Why it is needed | Simpler, and why not |
|---|---|---|
| A background script that acts, and a page that is kept on the device | Nothing else can show a notification while Winnow is closed, or a message while it is out of reach (FR-016, FR-017) | Leaving the press to the browser: it was still waiting after 12 seconds |
| Own code for the encryption, about 60 lines | The standard functions of .NET do the work, and the example of the standard proves it | A package: brings a library of cryptography along, or leaves most of the work here |
| A preference of a device that the server stores | The server does the sending. 010's contract puts such preferences only into the browser | Only in the browser: impossible |
| Tests by hand: a real push service, opening and focusing a window from a press, a phone, Safari | Browsers allow a window only after a real press, and default tests must not call the network | The decisions of the script are tested with stand-ins, and the address that it opens in a real browser |

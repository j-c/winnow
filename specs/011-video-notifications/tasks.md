---

description: "Task list for 011-video-notifications"
---

# Tasks: Be Told When a Gist Is Ready

**Input**: Design documents from `/specs/011-video-notifications/`

**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md),
[contracts/api.md](./contracts/api.md), [contracts/push-services.md](./contracts/push-services.md), [contracts/interface.md](./contracts/interface.md),
[quickstart.md](./quickstart.md)

**Tests**: REQUIRED (constitution, Principle V). In each phase the test tasks come first and must fail before the implementation starts. Acceptance
tests are named `US{n}_S{m}_{Description}` after the scenario they prove. They are in folders `Notifications/`, because earlier specs use the same numbers.

**Organization**: By user story. All of US1, US2 and US3 are P1. US3 comes before US2, because the trial on the phone needs it, and US2 is mostly words for
what the trial may still change.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependency on unfinished tasks)
- **[Story]**: The user story the task belongs to (US1–US4)
- Field rules are cited as `data-model.md Entity.field` and are not restated

## Path Conventions

From [plan.md](./plan.md#project-structure). "api.md", "push-services.md" and "interface.md" are the three [contracts](./contracts). "The invented device"
is a browser that only the tests have, with its private key. "The invented push service" answers as a test says and keeps what it got.

## Rules for every task

- Everything stays on the branch `claude/sharp-planck-6kiqca` and is merged once, after the last task, when the owner says yes.
- No package, no configuration, and no change to the content security policy. If a task seems to need one, stop and say so.
- No default test calls a push service or the network. A call that no test expects fails that test (FR-029).
- Endpoint, `p256dh`, `auth`, Winnow's private key, titles and verdicts are never written to a log, also not while trying something.
- `ui/public/sw.js` handles marked addresses only. Winnow has to open also when the script is wrong.
- Nothing is written to `localStorage`. What the device keeps is in one cache, and only while notifications are on.
- Delivering a message needs the whole Chromium (`Channel = "chromium"`). Everything else runs in all engines of `WINNOW_BROWSERS`. Browser tests
  wait for a state and never for a time, except where the time is what they measure.
- After a change in `ui/`, build it before the browser tests.

---

## Phase 1: Setup

**Purpose**: A known starting point.

- [ ] T001 Record in `specs/011-video-notifications/checklists/validation.md` what passes and fails on the unchanged code: the checks on GitHub for the commit of `main` that the branch starts from, and `scripts/run-tests.sh code` on the branch
- [ ] T002 Let the owner time five shares from the YouTube app to the Winnow of today (quickstart §1, before the trial). Record the times in `specs/011-video-notifications/checklists/validation.md`, without models of devices, names of hosts, or what was shared
- [ ] T003 [P] Let tracked files name the hosts of push-services.md "Which addresses", and no others, in `tests/Winnow.Core.Tests/RepoHygieneTests.cs`
- [ ] T004 [P] Let `npm run check` cover the scripts that are not built: `ui/public/` without `sw.js` in `ui/tsconfig.json`, and `ui/public/sw.js` with the types of a background script in a new `ui/tsconfig.worker.json`, both in `ui/package.json`. An invented mistake in each is found

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: A browser can be turned on and off, and the first notification reaches it.

**⚠️ CRITICAL**: No user story starts before this phase is complete. The API is never there without the check of addresses (T005, T015).

### Tests (write first)

- [ ] T005 [P] Tests for push-services.md "Which addresses": each of the four hosts; another host, `http`, another port, a user name, a host that only ends alike, a subdomain of a host without `*`, an IP address, nothing, no address at all (FR-021), in `tests/Winnow.Core.Tests/Notifications/PushServicesTests.cs`
- [ ] T006 [P] Tests for every row of push-services.md "Answers": what follows, the waits up to an hour, `Retry-After` shorter and longer, as seconds and as a date, and the end after a day (FR-007), in `tests/Winnow.Core.Tests/Notifications/SendingPolicyTests.cs`
- [ ] T007 [P] Write the invented device in `tests/Winnow.TestSupport/InventedDevice.cs` (makes its keys, gives what a browser gives, decrypts by RFC 8291 and checks the signed statement) and the invented push service in `tests/Winnow.TestSupport/FakePushService.cs` (answers, refuses, stays silent before or after it took the message, hangs; fails for a call that was not expected)
- [ ] T008 Tests for the encryption: the example of RFC 8291 appendix A byte for byte; a message read again by the invented device; another key pair and salt each time; the longest message of data-model.md "Notification" in the widest letters within 2744 bytes; the statement of push-services.md "The call" (FR-019), in `tests/Winnow.Infrastructure.Tests/Notifications/PushEncryptionTests.cs`
- [ ] T009 [P] Tests for both rows of data-model.md "Winnow's key for push services": the same after a restart; another secret, another key; the file readable only by its user; two starts at once make one key; a file that is damaged is an error that names it; the start says where the key comes from and never the key (FR-023), in `tests/Winnow.Infrastructure.Tests/Notifications/PushKeyTests.cs`
- [ ] T010 Tests for one call: exactly the headers of push-services.md "The call" and no others; a redirect is not followed; an address that is not on the list is not called; each of the five failures of research R5, with a real connection to a listener of the test, and whether the message had left; nothing of .NET's own about the call in the log, in `tests/Winnow.Infrastructure.Tests/Notifications/PushClientTests.cs`
- [ ] T011 [P] Tests for storing devices on SQLite and PostgreSQL: put, replaced with the old `Since`, removed, all others removed, counted; and the two migrations on a database of each earlier release, in `tests/Winnow.Infrastructure.Tests/Persistence/NotifiedDeviceTests.cs` and `tests/Winnow.Infrastructure.Tests/Persistence/MigrationTests.cs`
- [ ] T012 Tests for every row of api.md, with `none` and `forms`: an endpoint of 2048 and of 2049 characters; 401, no token, a form and a foreign origin (FR-022); nothing stored when the first notification was not taken (FR-011); no answer and no log line with endpoint, keys or title (FR-023); the operations match `openapi.yaml` (FR-027), in `tests/Winnow.Web.Tests/Notifications/NotificationsApiTests.cs`
- [ ] T013 [P] Tests without a browser for turning on and off: what is asked of the browser and of Winnow, in which order, and that nothing is left after a failure at each step; a newer background script is waited for (research R9), in `ui/tests/notifications.test.ts`
- [ ] T014 Write what the browser tests share in `tests/Winnow.E2E.Tests/Notifications/NotificationsTest.cs` (the whole Chromium with notifications allowed, an invented subscription, a message delivered by the tools for developers, the notifications that are shown, a press), and with it the tests of this phase in `tests/Winnow.E2E.Tests/Notifications/OnAndOffTests.cs`: on, the first notification, off, and nothing kept afterwards

### Implementation

- [ ] T015 [P] The list of push services in `src/Winnow.Core/Notifications/PushServices.cs` (T005)
- [ ] T016 [P] What follows from an answer in `src/Winnow.Core/Notifications/SendingPolicy.cs` (T006)
- [ ] T017 [P] The message as a record with `data-model.md Notification.item`, `data-model.md Notification.video`, `data-model.md Notification.title` and `data-model.md Notification.text`, and the first notification, in `src/Winnow.Core/Notifications/Notification.cs`
- [ ] T018 [P] Encryption and statement in `src/Winnow.Infrastructure/Notifications/PushEncryption.cs` (T008)
- [ ] T019 The key in `src/Winnow.Infrastructure/Notifications/PushKey.cs`, with the secret handed on by `src/Winnow.Web/Auth/DataProtectionSetup.cs` and the line at the start in `src/Winnow.Web/Program.cs` (T009)
- [ ] T020 One call in `src/Winnow.Infrastructure/Notifications/PushClient.cs`, which notes whether the message had begun to leave, without .NET's logging of calls; registered in `src/Winnow.Infrastructure/InfrastructureServiceCollectionExtensions.cs`; the invented push service in its place in `tests/Winnow.TestSupport/WinnowAppFactory.cs` (T010, needs T015 to T019)
- [ ] T021 The device in `src/Winnow.Core/Notifications/NotifiedDevice.cs` with `data-model.md Notified device.Id`, `data-model.md Notified device.Endpoint`, `data-model.md Notified device.P256dh`, `data-model.md Notified device.Auth` and `data-model.md Notified device.Since`; its store in `src/Winnow.Core/Notifications/INotifiedDeviceStore.cs` and `src/Winnow.Infrastructure/Notifications/NotifiedDeviceStore.cs`; the table in `src/Winnow.Infrastructure/Persistence/WinnowDbContext.cs` with a migration each in `src/Winnow.Infrastructure/Persistence/Sqlite/Migrations/` and `src/Winnow.Infrastructure/Persistence/Postgres/Migrations/` (T011)
- [ ] T022 The operations and codes of api.md in `specs/001-youtube-gist/contracts/openapi.yaml`, the table in `specs/001-youtube-gist/data-model.md`, and the codes in `src/Winnow.Web/Api/Problems.cs`
- [ ] T023 The operations in `src/Winnow.Web/Api/NotificationEndpoints.cs`, mapped in `src/Winnow.Web/Program.cs` (T012, needs T020 to T022)
- [ ] T024 The background script shows a message and takes over at once from an older one, in `ui/public/sw.js`. "The script does nothing" in `tests/Winnow.Web.Tests/Add/InstallingTests.cs` becomes what is true from now on
- [ ] T025 The calls in `ui/src/api/notifications.ts`; turning on and off in `ui/src/state/notifications.ts`, with the first row of data-model.md "On the device" (T013, needs T022)
- [ ] T026 The section with its text, "On", "Off" and the two buttons in `ui/src/settings/Notifications.vue`, put into `ui/src/settings/SystemSettings.vue`, and its name in the summary in `ui/src/settings/groups.ts` (T014, needs T023 to T025)

**Checkpoint**: The owner could turn notifications on, and would get the first one. No video causes one yet.

---

## Phase 3: User Story 1 - Know that a gist is ready without looking (Priority: P1) 🎯 MVP

**Goal**: Each finished video is told to each device once, in the right words, and a press opens its gist.

**Independent Test**: With notifications on, add a video, close Winnow, and wait. The notification comes, and pressing it opens that gist.

### Tests for User Story 1 (write first)

- [ ] T027 [P] [US1] Tests for every row of the texts in data-model.md "Notification"; the link when there is no title; a title of 200 and of 201 characters, and one that is cut beside an emoji or an accent; markup that stays as it is; nothing of the reason, the ratings, the tags or the failure (FR-003, FR-003a), in `tests/Winnow.Core.Tests/Notifications/NotificationTextTests.cs`
- [ ] T028 [P] [US1] Tests that the four ends of push-services.md "When" tell exactly once and only after the item was stored, and that nothing else does: an automatic retry, each step on the way, a new suggestion, a rating, the check, a result that is discarded, an item that goes on after a restart (FR-001, FR-002, FR-004), in `tests/Winnow.Core.Tests/Items/ItemProcessorTests.cs` and `tests/Winnow.Core.Tests/Items/ReprocessorTests.cs`
- [ ] T029 [P] [US1] Tests for the sender with a clock that the test moves: no device, no call, and the item is not read (FR-020, SC-006); each device by itself; sent again only if it had not left (FR-004); a gone device is forgotten (FR-014); turned off between two tries; a deleted item; a push service that hangs does not hold up the next gist (FR-024); the log of each row of push-services.md "Answers", without anything secret (FR-014a), in `tests/Winnow.Infrastructure.Tests/Notifications/NotificationSenderTests.cs`
- [ ] T030 [P] [US1] Tests through the whole app, from the added link to what the invented device decrypts: `US1_S1`, `US1_S3`, `US1_S4`, `US1_S5`, `US1_S7`, `US1_S8`, `US1_S9`; and everything that left, searched for title, link, verdict, name and address of Winnow (SC-005), in `tests/Winnow.Web.Tests/Notifications/US1_ToldTests.cs`
- [ ] T031 [P] [US1] Tests without a browser for interface.md "When a message arrives" and "When it is pressed": a visible window that says yes, one that says no, one that does not answer within half a second, two of which one says yes, hidden, no window, the browser cannot tell, Apple's push service, a message that cannot be read; the window that was used last, no answer within half a second, no window, a window that may not be focused, the first notification (FR-005, FR-006), in `ui/tests/sw.test.ts`; and when a page says that it shows the result: changed in the list, on the video's page, made again with the list and with its page open, more than a minute ago, ready from the start, another video, in `ui/tests/notifications.test.ts`
- [ ] T032 [US1] Browser tests in `tests/Winnow.E2E.Tests/Notifications/US1_ToldTests.cs`: `US1_S2` with Winnow open elsewhere, with unsaved words kept and given up, with the gist open already, and with the session over, so that the sign-in leads to the gist; `US1_S5` with three notifications, and the same video twice; `US1_S6` with the library and with that gist in view, and hidden; the notification comes with another gist open on a phone, with the settings open, with a search that does not have the video, with the library open when a gist was made again, and with the connection lost (FR-005); the marked address in a new window, without the mark afterwards, also after loading it again (needs T014)

### Implementation for User Story 1

- [ ] T033 [P] [US1] The words in `src/Winnow.Core/Notifications/NotificationText.cs` (T027)
- [ ] T034 [P] [US1] `src/Winnow.Core/Notifications/INotifier.cs` and its four calls in `src/Winnow.Core/Items/ItemProcessor.cs` and `src/Winnow.Core/Items/Reprocessor.cs`. `tests/Winnow.Infrastructure.Tests/Processing/DeleteWhileProcessingTests.cs` gets the new argument (T028)
- [ ] T035 [US1] The sender as a background service in `src/Winnow.Infrastructure/Notifications/NotificationSender.cs`, registered in `src/Winnow.Infrastructure/InfrastructureServiceCollectionExtensions.cs` (T029, T030, needs T033 and T034)
- [ ] T036 [US1] The questions to a window, whether it shows the result and whether it may leave, and the press in `ui/public/sw.js` (T031)
- [ ] T037 [US1] The page answers the script whether it shows the result (interface.md "When a message arrives"), asks about unsaved words, loads the marked address, and takes the mark out of it, in `ui/src/state/notifications.ts` and `ui/src/main.ts` (T031, T032, needs T036)

**Checkpoint**: The whole feature for a device that can always reach Winnow.

---

## Phase 4: User Story 3 - Press a notification while Winnow is out of reach (Priority: P1)

**Goal**: A press never ends in a long wait or in the browser's own error, and nothing else gets slower for it.

**Independent Test**: With notifications on, take the device out of reach but leave it on the internet, and let a gist be made. Press the notification,
read the message, bring Winnow back into reach, and press "Try again".

### Tests for User Story 3 (write first)

- [ ] T038 [P] [US3] Tests without a browser for every row of interface.md "The marked address", with both limits, a redirect, 404, 502, 503 and 504, a certificate that is not Winnow's, and a message page that is missing; every other address is left alone, with and without `addRoutes`, in `ui/tests/sw.test.ts`
- [ ] T039 [P] [US3] Tests without a browser for interface.md "The message": what was kept, nothing kept, markup in the title, an invented video that is none, "Trying…", "Still out of reach.", and the answers to the script: it never shows a result, in `ui/tests/unreached.test.ts`
- [ ] T040 [P] [US3] `US3_S5`, the `TTL` at the first and at a later try, and the end after a day, in `tests/Winnow.Infrastructure.Tests/Notifications/NotificationSenderTests.cs`
- [ ] T041 [US3] Browser tests in `tests/Winnow.E2E.Tests/Notifications/US3_OutOfReachTests.cs`: `US3_S1` with Winnow cut off; `US3_S2` with a Winnow that refuses, one that stays silent (under 5 seconds, measured), and a proxy's 404 and 502; Winnow's own answer for a gist that there is not stays Winnow's; `US3_S3`, also that nothing is tried without a press; `US3_S4`; a second notification comes while the message is in view, and its press uses the same window; accessibility in light and dark at 320 px. The press needs Chromium, the marked address and the page run in every engine (needs T014)
- [ ] T042 [P] [US3] Browser tests that nothing else changes (FR-018): the script is not asked for the library, a gist, or a form to `/add` (SC-007); the same pages work in every engine without `addRoutes`; only what data-model.md "On the device" names is kept, and nothing of it when notifications are off, in `tests/Winnow.E2E.Tests/Notifications/NothingElseTests.cs`. `tests/Winnow.E2E.Tests/Adding/US1_NothingKeptTests.cs` stays as it is

### Implementation for User Story 3

- [ ] T043 [P] [US3] The message in `ui/public/unreached.html` and `ui/public/unreached.js`, in the colours of `ui/public/css/tokens.css` (T039). Allow both files in `tests/Winnow.E2E.Tests/Interface/DocumentedRequests.cs`
- [ ] T044 [US3] The marked address with its limits, the way past the script, and what a pressed notification said, in `ui/public/sw.js` (T038, T041, T042)
- [ ] T045 [US3] Keep the message page when notifications are turned on and read it again at each start; remove what was kept about an item when its gist was opened, and everything when they are turned off, in `ui/src/state/notifications.ts`, called at the start from `ui/src/main.ts` after the page has loaded (T042)
- [ ] T046 [US3] **The trial.** Let the owner build the image of the branch with `scripts/build-image.sh`, run a copy with data of its own, and go through quickstart §1. Write what happened into `specs/011-video-notifications/checklists/validation.md`, as in T002. If row 1, 2 or 3 fails, stop. If a time does not hold (SC-003, SC-004, SC-007), correct research R5, R7 or R8 and the contracts first, then the code. Phase 5 starts when the owner says so

**Checkpoint**: What only a phone can show is known. Nothing after this can still overturn the design.

---

## Phase 5: User Story 2 - Turn notifications on for this device (Priority: P1)

**Goal**: The section always shows how things really are, and says what to do.

**Independent Test**: On a device that has never had them, turn notifications on, see the first one arrive, turn them off, and add a video. Nothing comes.

### Tests for User Story 2 (write first)

- [ ] T047 [P] [US2] Tests without a browser for which row of interface.md "The section in the settings" holds, two at a time in the order of the table; for iPhone, iPad and a Mac; and for keeping up at the start: known, a changed address, a changed address that was turned off meanwhile, another key of Winnow, no session, Winnow out of reach (research R9); and that turning off goes through without Winnow, in `ui/tests/notifications.test.ts`
- [ ] T048 [P] [US2] Tests that the link to the description of the app stays on Android, iPhone and iPad and goes on a computer (research R10), in `ui/tests/installing.test.ts`
- [ ] T049 [US2] Browser tests `US2_S1` to `US2_S7` in `tests/Winnow.E2E.Tests/Notifications/US2_TurnOnTests.cs`: each table of the section in each layout, also when Winnow cannot be asked (never "Off") and when turning off fails; at most one press besides the browser's question (SC-002); the state after coming back from the browser's settings; a page that was open since before the update; nothing about notifications and no question of the browser anywhere else (FR-008); what a screen reader is told (needs T014)

### Implementation for User Story 2

- [ ] T050 [US2] Every state, and keeping up at each start, in `ui/src/state/notifications.ts`, beside what T045 does there (T047)
- [ ] T051 [US2] The words of the tables and "Try again" in `ui/src/settings/Notifications.vue` (T049, needs T050)
- [ ] T052 [P] [US2] Keep the link on iPhone and iPad in `ui/src/state/installing.ts` (T048)

**Checkpoint**: Somebody who knows nothing about it can turn notifications on, or learns what is missing.

---

## Phase 6: User Story 4 - Stop the notifications of a device that I no longer have (Priority: P2)

**Goal**: No device gets notifications that its owner has given up.

**Independent Test**: Turn notifications on for two devices, turn off the other one from the first, and add a video. Only the first is told.

### Tests for User Story 4 (write first)

- [ ] T053 [P] [US4] Browser tests `US4_S1`, `US4_S2` and `US4_S3` with two devices in `tests/Winnow.E2E.Tests/Notifications/US4_OtherDevicesTests.cs`: one and several others; asked once, and "no"; a failure, which is said and leaves the number; from a device that is off itself; the other one says "Off" when it is opened and does not turn itself on again; signing out with Winnow slow and with Winnow cut off; the end of a session by its age changes nothing (FR-013) (needs T014)
- [ ] T054 [P] [US4] Tests without a browser for signing out: still on when unsaved words keep the owner here; otherwise turned off first, at most 3 seconds, everything kept is removed, and the sign-out goes on whatever happens, in `ui/tests/notifications.test.ts`

### Implementation for User Story 4

- [ ] T055 [US4] The number of other devices and "Turn off on all other devices" with its question and its failure in `ui/src/settings/Notifications.vue` (T053)
- [ ] T056 [US4] Turn off before signing out, and after the question about unsaved words, in `ui/src/state/session.ts` and `ui/src/state/notifications.ts` (T053, T054)

**Checkpoint**: All four stories work.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: The documents, and the checks before a release.

- [ ] T057 [P] Add the section in each state to the walk through everything in `tests/Winnow.E2E.Tests/Interface/EveryStateTest.cs`, and to the tests with the keyboard alone and with the accessibility check in `tests/Winnow.E2E.Tests/Interface/US6_KeyboardTests.cs` and `tests/Winnow.E2E.Tests/Interface/US6_AccessibilityTests.cs` (FR-028)
- [ ] T058 [P] Check in `scripts/container-smoke-test.sh` that the message page is served, and that the key for push services is made in the data directory, readable only by its user
- [ ] T059 [P] Describe notifications in `README.md` and `docs/deployment.md`: https and how a Winnow in a private network gets a certificate that devices trust; the four hosts; what the makers of browsers learn (research R11); what a new session key does; what was found out about a certificate of one's own authority (FR-026). Add the key to `Winnow:DataDirectory` and `DataProtection:Key` in `docs/configuration.md`
- [ ] T060 [P] Lead "Next" in `docs/backlog.md` on to the settings without a secure address
- [ ] T061 [P] Note what changed in `specs/008-add-from-youtube/research.md` (R4), `specs/008-add-from-youtube/contracts/adding.md` and `specs/010-settings-redesign/contracts/settings.md`, and check that the note at 008 FR-030 is still true
- [ ] T062 Run `scripts/run-tests.sh` with PostgreSQL and all three engines, `scripts/lint.sh`, `scripts/container-smoke-test.sh` and `scripts/secret-scan.sh`. Nothing is skipped. No package, no configuration, and the same content security policy
- [ ] T063 Let the owner go through quickstart §3 with the finished feature. SC-001, SC-003 and SC-004 are measured there. Write what happened into `specs/011-video-notifications/checklists/validation.md`, and name what was not tried
- [ ] T064 Check the finished feature against the constitution, and add the result and anything that was built differently to `specs/011-video-notifications/plan.md`

---

## Dependencies & Execution Order

### Phases

- **Setup** (T001–T004) → **Foundational** (T005–T026) → **US1** (T027–T037) → **US3** (T038–T046) → **US2** (T047–T052) → **US4** (T053–T056) → **Polish**
  (T057–T064)
- **US1** needs the foundation.
- **US3** needs the press of US1 (T036) and the mark (T037). T040 needs the sender (T035).
- **US2** and **US4** need the foundation, and US2 the start that T045 adds. They wait for the trial (T046) because it can still change what they say. US4
  needs T050 for the device that was turned off from elsewhere.

### Inside the phases

- Tests first, and they fail; then rules, then the server, then the device.
- T002 has to be done before the owner's Winnow is changed, so before T046 at the latest.
- T008, T010, T012 and T014 need T007, so they have no [P]. The first three can run together after it. T005 and every later task that names a host need T003.
- T020 needs T015 to T019. T023 needs T020 to T022. T026 needs T023 to T025.
- T035 needs T033 and T034. T037 needs T036. T044 needs T043 for the page it shows, T045 needs T044.
- T063 needs T062. T064 is the last one.
- Changed more than once, so one after the other: `ui/public/sw.js` (T024, T036, T044), `ui/src/state/notifications.ts` (T025, T037, T045, T050, T056),
  `ui/src/settings/Notifications.vue` (T026, T051, T055), `ui/src/main.ts` (T037, T045), `src/Winnow.Web/Program.cs` (T019, T023),
  `src/Winnow.Infrastructure/InfrastructureServiceCollectionExtensions.cs` (T020, T035), `ui/tests/sw.test.ts` (T031, T038),
  `ui/tests/notifications.test.ts` (T013, T031, T047, T054), `tests/Winnow.Infrastructure.Tests/Notifications/NotificationSenderTests.cs` (T029, T040).

### Parallel examples

- **Setup**: T003 and T004 together, beside T001.
- **Foundation**: T005, T006, T007, T009, T011 and T013 together, then T008, T010 and T012 together; then T015 to T018 together.
- **US1**: T027 to T031 together; then T033 and T034 together.
- **US3**: T038, T039, T040 and T042 together; T043 beside them.
- **US2**: T047 and T048 together; T052 beside T050.
- **US4**: T053 and T054 together.
- **Polish**: T057 to T061 together.

---

## Implementation Strategy

**MVP**: Phases 1 to 3. It is of use on a computer in the same network. For a Winnow in a private network the feature is only whole with Phase 4, so the
trial comes after that.

**The trial decides.** Phases 1 to 4 are almost three quarters of the tasks. That much is needed to try it with real code. A throwaway page would answer
rows 3 to 6 sooner, but not what counts most: whether Winnow's own sending, script and message work together on a phone.

**One release**: everything is merged together.

**Where to stop and look**, and what only the owner can do:

| After | The owner |
|---|---|
| T001 | Times five shares with the Winnow of today (T002) |
| T045 | Goes through the trial on the phone (T046), and says whether to go on |
| T062 | Goes through quickstart §3, before the release (T063) |

---

## Where each requirement is built and proven

| Requirement | Built | Proven |
|---|---|---|
| FR-001 | T034, T035 | T028, T030 |
| FR-002 | T034 | T028, T030 |
| FR-003 | T017, T033 | T027, T030 |
| FR-003a | T033 | T027, T030 |
| FR-004 | T020, T034, T035 | T010, T028, T029, T032 |
| FR-005 | T036, T037, T043 | T031, T032, T039, T041 |
| FR-006 | T036, T037 | T031, T032 |
| FR-007 | T016, T035 | T006, T040 |
| FR-008 | T021, T026 | T011, T049 |
| FR-009 | T026 | T014, T049 |
| FR-010 | T050, T051, T052 | T047, T048, T049 |
| FR-011 | T021, T023, T025 | T011, T012, T013, T014, T049 |
| FR-012 | T023, T055 | T012, T053 |
| FR-013 | T056 | T053, T054 |
| FR-014 | T035 | T029 |
| FR-014a | T020, T035 | T010, T029 |
| FR-015 | T020, T035 | T046 |
| FR-016 | T017, T024 | T030, T041 |
| FR-017 | T043, T044 | T038, T039, T041, T046 |
| FR-018 | T044, T045 | T038, T042 |
| FR-019 | T018 | T008, T030 |
| FR-020 | T035 | T029, T030 |
| FR-021 | T015, T020 | T005, T010, T012 |
| FR-022 | T023 | T012 |
| FR-023 | T019, T020, T023 | T009, T010, T012, T029 |
| FR-024 | T034, T035 | T029 |
| FR-025 | T019 | T009, T062 |
| FR-026 | T059 | T063 |
| FR-027 | T022 | T012 |
| FR-028 | T026, T043, T051, T055 | T041, T049, T057, T063 |
| FR-029 | T007, T020 | T007, T062 |
| SC-001 | T035 | T046, T063 |
| SC-002 | T025, T026 | T046, T049 |
| SC-003 | T035 | T046, T063 |
| SC-004 | T044 | T041, T046, T063 |
| SC-005 | T018, T020 | T030 |
| SC-006 | T035 | T029 |
| SC-007 | T044 | T002, T042, T046 |

| Scenario | Test |
|---|---|
| US1-S1, US1-S3, US1-S4, US1-S7, US1-S8, US1-S9 | T030 |
| US1-S2, US1-S6 | T032 |
| US1-S5 | T030, T032 |
| US2-S1 to US2-S7 | T049 |
| US3-S1 to US3-S4 | T041 (S1 on a real phone: T046) |
| US3-S5 | T040 |
| US4-S1 to US4-S3 | T053 |

| Edge case | Test |
|---|---|
| No title; no suggestion | T027 |
| In view, without a connection or with something else on the screen | T032, T041 |
| Deleted before or after | T029, T032 |
| The session is over, with and without signing out | T032, T053 |
| The push service fails for a moment, for good, or reports a device as gone | T029 |
| The browser changes its address, or blocks notifications | T047, T049 |
| Put back from a backup; another session key | T009, T047 |
| Ready twice within moments; stopped in between; a restart while one is waiting | T028, T029 |
| Another machine has Winnow's address | T038 |
| The browser was not running | T063 |
| A share while Winnow is out of reach | T042 |

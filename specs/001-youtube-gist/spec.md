# Feature Specification: YouTube Gist

**Feature Branch**: `001-youtube-gist`

**Created**: 2026-11-23

**Status**: Implemented; what was deferred is listed in [checklists/validation.md](./checklists/validation.md)

**Partly replaced by** [spec 003](../003-owner-taste/spec.md): the verdict and the marks for parts worth jumping to are no longer part of the gist
(FR-012, FR-012a), and a verdict can be made again without deleting the item.

**Input**: User description: "YouTube gist: From a mobile-first web UI or an HTTP API, I submit a YouTube video URL. Winnow fetches the video's existing captions and uses a configurable LLM (provider-agnostic, direct or via proxy) to generate a gist: a short TL;DR, key points each with a timestamp linking into the video at that moment, and a "worth watching?" signal with a brief reason. Processing runs in the background with visible status (queued, fetching captions, summarising, done, failed), and I can submit more videos while others are processing. Completed gists are stored in a browsable library (newest first) where I can reopen them. Submitting an already-processed video shows the existing gist rather than reprocessing. Videos without available captions, invalid URLs, private or unavailable videos fail with a clear reason; a gist is never produced from partial content without saying so. Single user. Authentication is optional and configured by the deployer: none (explicit opt-in, startup warning), forms login (single username/password), or any standards-compliant OIDC provider restricted to one allowed identity; when enabled, the UI and API both require it. Runs as a Docker Swarm stack behind any (or no) reverse proxy. Out of scope: audio transcription for videos without captions, saving individual highlights, other content types, API tokens / non-browser clients, export."

## Clarifications

### Session 2026-11-23

- Q: When a transcript is too long for the configured model to read in one go, what should Winnow do? → A: Split it into sections, summarise each, then combine into one gist covering the whole video; mark partial only if a section fails.
- Q: Should Winnow keep each video's caption text after the gist is made? → A: Always keep the full timed captions and show a readable transcript view under the gist. Optionally keeping the video file itself is deferred to the audio-transcription feature (spec 3).
- Q: How should the "worth watching?" verdict be expressed? → A: Watch / Skim / Skip with a one-sentence reason and "who it's for". The verdict is advisory only: the decision is the user's, so the gist must give enough information to decide independently, and the app never hides, filters or acts on items based on the verdict.
- Q: What language should gists be written in when a video isn't in English? → A: Always one deployer-configured gist language (default English); quotes stay verbatim in the original language and the gist notes the video's language.
- Q: Where should each model call's record (provider, model, tokens, time taken, reported cost) be visible? → A: Logs and storage only; no UI for it in this feature.

### Session 2026-11-26

- Q: Which real model provider is used to validate this feature (live adapter tests, the live scenarios and SC-001 timing)? → A: Azure model inference (Microsoft Foundry) with API-key authentication: OpenAI-compatible model deployments through its OpenAI v1 endpoint, and Claude deployments through its Anthropic Messages endpoint. It is reached through the existing generic provider types by configuration alone, which also exercises FR-017 and SC-007; no Azure-specific provider type is added.

### Session 2026-12-13

- Q: The Azure subscription available for validation cannot deploy Claude. Does that block this feature? → A: No. Live validation goes ahead with an OpenAI-format model on Azure only. The live pass of the Anthropic adapter, and a live switch between provider types, are deferred; the adapter stays covered by the shared contract suite against a fake server. *(Superseded the same day by the next answer.)*
- Q: Is the Anthropic adapter validated live before this feature is merged? → A: Yes, against Claude on Amazon Bedrock, with an Amazon Bedrock API key. It is reached through the existing `anthropic` provider type by configuration alone.
- Q: Where does the verdict go on the gist page? → A: After the TL;DR and before the key points (it was below them). It may bias the reader, but it lets them filter quickly before committing to the key points; that trade-off is accepted.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Get the gist of a YouTube video (Priority: P1)

On my phone, I paste a YouTube link into Winnow. I see it being processed and, shortly
after, a gist appears: a few-sentence TL;DR, a list of key points each with a timestamp I
can tap to open the video at that moment, and a suggested verdict (Watch, Skim or Skip)
with a one-line reason and who the video is for. The verdict is only advice: the gist
gives me enough to make the call myself in a couple of minutes, whether that's to watch
it, jump to one part, or skip it.

**Why this priority**: This is the core value of Winnow: turning a long video into
something I can skim. Without it nothing else matters.

**Independent Test**: Submit a captioned public video and confirm a gist with a TL;DR,
timestamped key points and a verdict is shown, and that tapping a timestamp opens the
video at that time.

**Acceptance Scenarios**:

1. **Given** a public YouTube video with captions, **When** I submit its URL in the web
   UI, **Then** I see the submission accepted with a status, and when processing
   completes I see the gist without needing to resubmit.
2. **Given** a completed gist, **When** I tap a key point's timestamp, **Then** the
   video opens on YouTube at that point (within a few seconds of the stated time).
3. **Given** a completed gist, **When** I view it, **Then** I see the video's title,
   channel, duration and a link to the original video alongside the TL;DR, key points
   and verdict.
4. **Given** a completed gist, **When** I open its transcript, **Then** I see the full
   caption text with timestamps, each timestamp linking into the video at that point,
   and tapping a key point can take me to the matching place in the transcript.
5. **Given** a video URL in any common YouTube form (standard watch link, short share
   link, mobile link, Shorts link, link with a start time or playlist parameter),
   **When** I submit it, **Then** Winnow recognises the same video.
6. **Given** the gist was produced from auto-generated captions, **When** I view it,
   **Then** it indicates that the source captions were auto-generated.

---

### User Story 2 - Track processing and submit several videos (Priority: P2)

I find three videos in my feed and submit them one after another without waiting. I can
see each one's progress (queued, fetching captions, summarising, done, failed) and the
status updates by itself. If one fails, I see why in plain language and can retry it.

**Why this priority**: Videos come in batches when browsing a feed; waiting for each
one in turn defeats the purpose. Clear failures avoid silent gaps.

**Independent Test**: Submit several URLs in quick succession, including one invalid and
one without captions, and confirm each shows its own live status and the failures show
specific reasons.

**Acceptance Scenarios**:

1. **Given** a video is still processing, **When** I submit another URL, **Then** the
   second is accepted immediately and both show independent statuses.
2. **Given** a submission is in progress, **When** I keep the page open, **Then** its
   status changes are shown without me reloading the page.
3. **Given** a URL that is not a YouTube video, **When** I submit it, **Then** it is
   rejected straight away with a message saying it is not a recognised YouTube video
   URL, and nothing is queued.
4. **Given** a video that is private, deleted, age-restricted or region-blocked, **When**
   it is processed, **Then** it ends as failed with a reason saying the video is not
   available.
5. **Given** a video with no available captions, **When** it is processed, **Then** it
   ends as failed with a reason saying no captions are available, and no gist is
   produced.
6. **Given** a failed submission whose cause may be temporary (e.g. the LLM provider or
   YouTube was unreachable), **When** I choose retry, **Then** it is processed again from
   the start.
7. **Given** submissions are queued or in progress, **When** the app is restarted or
   redeployed, **Then** they continue to completion afterwards without being resubmitted.

---

### User Story 3 - Browse and revisit my gists (Priority: P2)

Later, I open Winnow and see a library of the videos I've winnowed, newest first, each
with title, channel, thumbnail and verdict, so I can find one and reopen its gist. If I
submit a video I've already done, I'm taken to the existing gist instead of waiting for
it again.

**Why this priority**: Gists are only useful if I can come back to them, and avoiding
duplicate processing saves time and LLM spend.

**Independent Test**: Process two videos, open the library, confirm both appear newest
first and open correctly; resubmit one and confirm the existing gist is shown with no
new processing.

**Acceptance Scenarios**:

1. **Given** I have completed gists, **When** I open the library, **Then** I see them
   ordered newest first, each showing title, channel, thumbnail, duration and verdict.
2. **Given** a video I have already gisted, **When** I submit its URL again (in any
   supported URL form), **Then** I am shown the existing gist and no new processing
   starts.
3. **Given** a video is already queued or in progress, **When** I submit it again,
   **Then** I am shown the existing in-progress item rather than a duplicate.
4. **Given** a gist in the library, **When** I delete it and confirm, **Then** it no
   longer appears and submitting the video again processes it afresh.
5. **Given** a library larger than one screen, **When** I scroll, **Then** older gists
   continue to load.

---

### User Story 4 - Use Winnow programmatically (Priority: P3)

From a script or tool, I can do through an HTTP API everything the web UI does: submit
a URL, check its status, fetch the finished gist, list the library and delete a gist.
These operations follow the same rules as the UI.

**Why this priority**: Future intake channels (CLI, share target, email, Discord) all
build on this. In this feature it is only used from the same authenticated browser
session or with auth disabled; non-browser credentials come later.

**Independent Test**: With auth disabled, submit a URL via the API, poll its status
until done, fetch the gist and confirm it matches what the UI shows.

**Acceptance Scenarios**:

1. **Given** auth is disabled, **When** I submit a URL via the API, **Then** I receive an
   identifier and initial status, and duplicate/validation rules match the UI.
2. **Given** an item identifier, **When** I request it via the API, **Then** I receive
   its status and, if done, the full gist (TL;DR, key points with timestamps and links,
   verdict and reason, video details) in a structured, machine-readable form.
3. **Given** auth is enabled and the request has no valid session, **When** I call any
   API operation, **Then** it is refused as unauthenticated and nothing is returned or
   changed.

---

### User Story 5 - Deployer chooses how Winnow is protected (Priority: P1)

As the person deploying Winnow, I choose one of three authentication modes in
configuration: none, a single username/password login form, or login through my own
OpenID Connect identity provider limited to my identity. Winnow works whether I run it
directly over HTTP or behind a reverse proxy that handles HTTPS.

**Why this priority**: The data and LLM credentials are personal; the app cannot be
deployed safely without this, so it ships with P1.

**Independent Test**: Start the app in each mode and confirm: in `none` mode pages load
without login and a warning is logged; in `forms` mode only the configured credentials
grant access; in `oidc` mode only the allowed identity from the provider gains access.

**Acceptance Scenarios**:

1. **Given** the mode is `none`, **When** the app starts, **Then** it logs a clear
   warning that authentication is disabled, and all pages and API operations work
   without login.
2. **Given** no authentication mode is configured at all, **When** the app starts,
   **Then** it refuses to start and explains that a mode must be chosen explicitly.
3. **Given** the mode is `forms`, **When** I visit any page while logged out, **Then**
   I am sent to a login form; correct credentials take me to the page I asked for and
   wrong ones show a generic error that does not reveal which part was wrong.
4. **Given** the mode is `forms`, **When** repeated failed logins occur, **Then** further
   attempts are temporarily slowed or blocked.
5. **Given** the mode is `oidc`, **When** I visit any page while logged out, **Then** I
   am sent to the configured identity provider and, after signing in as the allowed
   identity, returned to the page I asked for.
6. **Given** the mode is `oidc`, **When** someone signs in at the provider as an identity
   other than the allowed one, **Then** Winnow denies access and creates no session.
7. **Given** I am logged in (forms or oidc), **When** I log out, **Then** my session ends
   and protected pages require login again.
8. **Given** Winnow is behind an HTTPS reverse proxy with its external address
   configured, **When** I log in, **Then** redirects and identity provider callbacks use
   the external HTTPS address and the session cookie is marked secure.
9. **Given** Winnow is accessed directly over plain HTTP, **When** I use it, **Then** it
   works fully (login included, where enabled).
10. **Given** auth is enabled, **When** an unauthenticated client requests the health
    check, **Then** it receives the health status (and nothing else).

---

### Edge Cases

- Very long videos (several hours): the transcript is split into sections that fit the
  configured model, each section is summarised, and the results are combined into one
  gist covering the whole video. Key point timestamps from every section stay valid.
- A section fails to summarise after retrying: the gist is still produced from the other
  sections but is marked partial, naming the time ranges it does not cover.
- Very short videos (under 3 minutes, including Shorts): a gist is still produced, with
  as few as one key point.
- Captions in a language other than the configured gist language: the gist is written in
  the configured language, quotes remain verbatim in the original language, and the gist
  notes the original caption language.
- Multiple caption tracks: human-made captions are preferred over auto-generated; the
  video's original language is preferred over translations.
- Live streams that have not ended or premieres that have not aired: fail with a reason
  saying the video is not yet available.
- Music videos or videos with almost no speech: if captions are absent or contain too
  little speech to summarise (below a configurable minimum word count), the item fails with a reason
  saying there is too little speech to summarise, rather than inventing content.
- LLM provider returns an error, times out or returns malformed output: the item fails
  with a reason that names the problem (provider unavailable / invalid response) and can
  be retried; no half-formed gist is stored.
- LLM output cites a timestamp outside the video's duration or not supported by the
  transcript: that key point is corrected to a valid caption timestamp or dropped, never
  shown with an invalid link.
- YouTube refuses or rate-limits caption requests: fail with a reason that says so, as a
  retryable failure.
- The same URL submitted twice in quick succession: only one item is created.
- Session expires while a page is open: the next action sends me to log in and returns
  me afterwards.
- The configured identity provider is unreachable: login shows a clear error; nothing
  else is exposed.

## Requirements *(mandatory)*

### Functional Requirements

**Submission and validation**

- **FR-001**: Users MUST be able to submit a YouTube video URL from the web UI and via
  the HTTP API.
- **FR-002**: System MUST recognise the standard watch, short share, mobile, Shorts and
  embed URL forms, ignore extra parameters (start time, playlist, tracking), and
  identify the underlying video uniquely.
- **FR-003**: System MUST reject non-YouTube or unparseable URLs immediately, with a
  specific message, without queuing anything.
- **FR-004**: System MUST treat a submission for a video that already has a completed,
  queued or in-progress item as a duplicate and return that existing item instead of
  creating a new one.

**Background processing and status**

- **FR-005**: System MUST process submissions in the background so the UI and API stay
  responsive, and MUST allow new submissions while others are processing.
- **FR-006**: Each item MUST expose one of these statuses: queued, fetching captions,
  summarising, done, failed.
- **FR-007**: The web UI MUST show status changes for visible items without a manual
  page reload.
- **FR-008**: Failed items MUST record a human-readable reason and whether the failure
  is likely temporary; users MUST be able to retry a failed item.
- **FR-009**: Queued and in-progress items MUST survive an application restart or
  redeploy and resume processing afterwards.

**Captions**

- **FR-010**: System MUST obtain the video's existing captions (human-made preferred,
  otherwise auto-generated; original language preferred) along with title, channel,
  duration, thumbnail and publish date. Every item MUST show a thumbnail, including one
  that is waiting or has failed (for example, no captions), so it can be recognised.
  A failed item also keeps its title, channel and duration whenever YouTube gave them.
- **FR-011**: System MUST fail an item with a clear reason when the video is invalid,
  private, deleted, age-restricted, region-blocked, not yet aired, or has no captions.
  It MUST NOT attempt audio transcription in this feature.

**Gist generation**

- **FR-012**: System MUST generate, in the configured gist language, a gist containing:
  a TL;DR of at most three sentences; between 3 and 12 key points (1–12 for videos under 3 minutes),
  each with a start timestamp; a suggested verdict of **Watch**, **Skim** or **Skip**
  with a one-sentence reason; and a short "who it's for" statement describing the
  audience the video suits (e.g. prior knowledge assumed, depth, style).
- **FR-012a**: When the verdict is **Skim**, it MUST identify which key points are worth
  jumping to.
- **FR-012b**: The verdict MUST be presented as a suggestion and shown after the TL;DR and
  before the key points, so the user can filter quickly before reading on. The gist MUST contain enough information for the user to decide
  without relying on the verdict. The system MUST NOT hide, filter, sort, archive or
  otherwise act on items based on the verdict.
  *Changed by [spec 005](../005-gist-tags/spec.md): the verdict stands with the tags directly under the title, before the TL;DR.*
  *Since [spec 009](../009-library-search/spec.md) the owner can filter the library by verdict. Winnow itself still hides nothing.*
- **FR-012c**: The gist language MUST be a single deployer setting, defaulting to
  English. Quotations MUST remain verbatim in the caption language (per FR-014), and the
  gist MUST state the caption language when it differs from the gist language.
- **FR-013**: Every key point timestamp MUST fall within the video's duration and
  correspond to a point in the captions where that topic is discussed; each MUST link to
  the video at that time.
- **FR-014**: Any quotation in a gist MUST appear verbatim in the captions. Gists MUST
  NOT present claims, figures or quotes that are not in the source.
- **FR-014a**: Every temperature, length, weight or other measurement in a gist MUST have
  its unit, also where the speaker leaves it out, when the captions or the video's details
  make clear which one it is. In doubt, also when something only hints at one, the gist
  MUST give the number without a unit: none is better than a wrong one. A gist MUST keep
  the unit that the speaker uses and MUST NOT convert it.
  *Added on 2026-12-29.*
- **FR-015**: The gist MUST cover the whole transcript. When the transcript is too long
  for the configured model's input limit, the system MUST split it into sections that
  fit, summarise each, and combine the results into a single gist. It MUST NOT silently
  truncate. If any section cannot be summarised, the gist MUST be marked partial and
  state which time ranges it does not cover.
- **FR-015a**: The input limit used for splitting MUST be configurable per model, so that
  smaller models still produce complete gists.
- **FR-016**: The gist MUST show whether the captions were human-made or auto-generated,
  and their language.
- **FR-016a**: The system MUST store the full timed captions used for every completed
  item for as long as the item exists, and delete them with the item.
- **FR-016b**: Users MUST be able to view the stored transcript for a completed gist as
  readable text with timestamps that link into the video. Each key point MUST link to
  its position in the transcript. The transcript view MUST be readable on a phone-sized
  screen and MUST NOT obscure the gist (e.g. collapsed by default or on its own view).
  *Changed by [spec 004](../004-interface-rearchitecture/spec.md): folded on a phone; on wider
  screens always open in a column beside the gist.*
- **FR-017**: The LLM provider, model and endpoint used for gist generation MUST be set
  by configuration and changeable without code changes; both direct provider access
  and access through a compatible proxy/gateway MUST be supported.
- **FR-018**: Each LLM call MUST record the provider, model, token usage (where
  returned), latency and outcome. If the provider or proxy reports a cost, it MUST be
  recorded as reported; the system MUST NOT estimate cost. These records MUST be
  written to the application log and persisted, but are not shown in the web UI in this
  feature.
- **FR-019**: Each stored gist MUST record which provider and model produced it.
- **FR-020**: Only the content needed to produce the gist (captions and video details)
  MUST be sent to the configured LLM provider.

**Library**

- **FR-021**: Users MUST be able to browse all items, newest first, each showing title,
  channel, thumbnail, duration, status and (when done) verdict, with older items loading
  progressively.
- **FR-022**: Users MUST be able to open any completed gist from the library.
- **FR-023**: Users MUST be able to delete an item after confirming; deleting it allows
  the video to be submitted and processed again.

**API**

- **FR-024**: The HTTP API MUST support: submit URL, get item (status and gist), list
  items (paged, newest first), retry a failed item and delete an item, with the same
  validation, duplicate and authorisation rules as the web UI.
- **FR-025**: API responses MUST be structured and machine-readable, and errors MUST
  include a stable error code and a human-readable message.

**Authentication**

- **FR-026**: The deployer MUST select one authentication mode: `none`, `forms` or
  `oidc`. The app MUST refuse to start if no mode is configured, or if the chosen mode
  lacks required settings.
- **FR-027**: In `none` mode, the app MUST log a prominent warning at startup that
  authentication is disabled.
- **FR-028**: In `forms` mode, the app MUST authenticate a single configured username
  and password. The password MUST be supplied only as a hash via the deployment's
  secret mechanism. Error messages MUST NOT reveal whether the username or the password
  was wrong, and repeated failed attempts MUST be throttled.
- **FR-029**: In `oidc` mode, the app MUST work with any standards-compliant OpenID
  Connect provider configured by issuer address, client ID and client secret, MUST
  verify the identity returned, and MUST grant access only to the configured allowed
  identity (by subject or email). It MUST NOT contain provider-specific behaviour.
- **FR-030**: When auth is enabled, every page and API operation MUST require a valid
  session, except the health check and the login/callback flow. Unauthenticated
  page visits MUST redirect to login and return to the original page afterwards;
  unauthenticated API calls MUST be refused without redirect.
  *Since [spec 008](../008-add-from-youtube/spec.md) the address `/add` also answers without a session,
  but then only leads to the sign-in (008 FR-022, FR-023).*
- **FR-031**: Users MUST be able to log out, which ends the session.
- **FR-032**: Sessions MUST expire after a configurable period (default 30 days). Session
  cookies MUST be inaccessible to page scripts, restricted against cross-site use, and
  marked secure whenever the external address is HTTPS.

**Deployment and operation**

- **FR-033**: The app MUST run as a Docker Swarm stack, with a stack file and example
  configuration in the repository that use placeholder values only.
- **FR-034**: All secrets (LLM credentials, OIDC client secret, password hash, session
  key) MUST be read from mounted secret files; they MUST NOT be logged or exposed by any
  page or API response.
- **FR-034a**: The session key (which protects session and anti-forgery cookies) MUST be
  taken from a secret when one is provided, so sessions stay valid wherever in the
  swarm the app runs. If no secret is provided, the app MUST use a key stored on the
  data volume, generating one there on first start.
- **FR-035**: The app MUST work directly over HTTP and behind any TLS-terminating reverse
  proxy. It MUST accept a configured external base address used for redirects and
  callbacks, and trust forwarded headers only from configured trusted proxies.
- **FR-036**: The app MUST expose an unauthenticated health check that reveals no user
  data.
- **FR-037**: The gist library and item history MUST persist across restarts and
  redeploys.
- **FR-037a**: The deployer MUST be able to choose between a built-in file database on
  the data volume (the default; needs no extra service, and the service is pinned to one
  swarm node) and an external database server (lets the service run on any swarm node,
  together with the session key secret from FR-034a), by configuration only.
- **FR-038**: Documentation MUST include a reverse-proxy example using Traefik, presented
  as one option among others.

**Interface**

- **FR-039**: The web UI MUST be designed mobile-first: every function in this feature
  MUST be usable one-handed on a phone-sized screen (360 CSS pixels wide) without
  horizontal scrolling, and adapt to larger screens.

### Key Entities

- **Item**: One submitted video. Has the video's unique identifier, the submitted URL,
  status, failure reason and whether it is retryable, submission and completion times,
  and video details (title, channel, duration, thumbnail, publish date).
- **Transcript**: The captions used for an item: language, whether human-made or
  auto-generated, and timed text segments. Always stored for the life of the item and
  viewable alongside the gist.
- **Gist**: The result for a completed item: TL;DR, ordered key points, suggested
  verdict (Watch/Skim/Skip) with reason, "who it's for" statement, key points flagged as
  worth jumping to (Skim only), completeness note (full or partial with covered portion), and the provider
  and model that produced it.
- **Key Point**: A short statement with a start timestamp and link into the video;
  belongs to one gist.
- **LLM Call Record**: One call to an LLM provider: item it served, provider, model,
  token usage, latency, outcome, and reported cost if any.
- **Session**: An authenticated browser session for the single user, with expiry.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: For a captioned video up to 60 minutes long, the gist is available within
  3 minutes of submission under normal provider conditions.
- **SC-002**: I can read a gist and decide whether to watch, skim or skip in under 2
  minutes.
- **SC-003**: 100% of displayed key point timestamps fall within the video's duration
  and open the video at the stated time.
- **SC-004**: In a review of 10 gists against their videos, no gist contains a quote,
  figure or claim absent from the video.
- **SC-005**: 100% of failed items show a specific reason (invalid URL, unavailable
  video, no captions, provider error, YouTube refusal) rather than a generic error.
- **SC-006**: Resubmitting an already-processed video shows the existing gist in under
  2 seconds with no new LLM call.
- **SC-007**: Switching LLM provider or model (including via a proxy) requires only a
  configuration change and restart.
- **SC-008**: All user-facing functions are completed successfully on a 360-pixel-wide
  phone screen without horizontal scrolling.
- **SC-009**: In each auth mode, 100% of protected pages and API operations are
  inaccessible without a valid session, and an identity other than the allowed one
  never gains access in `oidc` mode.
- **SC-010**: After a redeploy, all previously completed gists remain available and
  any in-progress items complete without resubmission.

## Assumptions

- There is exactly one user; no accounts, roles or sharing exist (constitution
  Principle II).
- Gists are written in one configured language (default English) regardless of the
  video's language; per-submission language choice is out of scope.
- "Worth watching?" is judged on how much the full video adds beyond the gist (density,
  depth, demonstration value), not on a stored profile of my interests, which does not
  exist yet. Value means information, practical ideas, insight or sayings worth
  remembering; entertainment alone does not count, whatever the genre.
- Only public video metadata and captions are needed; no YouTube account or sign-in is
  used.
- The deployment's network is able to reach YouTube for captions; whether the hosting
  location is blocked by YouTube is a deployment risk to check during planning.
- Non-browser API access (API tokens) is deferred to the first non-browser client
  feature; until then the API is used with a browser session or with auth disabled.
- No prompt/model regeneration of an existing gist in this feature: delete and
  resubmit is the way to reprocess. *Since [spec 005](../005-gist-tags/spec.md) a gist can be reprocessed where it is.*
- Optionally keeping the video file itself is a planned follow-up, deferred to the audio
  transcription feature, which introduces media download and storage.
- Out of scope: audio transcription for videos without captions, saving individual
  highlights, other content types (podcasts, articles, papers, files), export, and
  intake channels other than the web UI and API.
- Live validation runs against Azure model inference (Microsoft Foundry) using API keys.
  Microsoft Entra ID (token) authentication to Azure is out of scope for this feature;
  models that accept only Entra ID cannot be used yet.
- Building and publishing container images via CI is handled by a separate follow-up
  feature; this feature only requires that the image builds.

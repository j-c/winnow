# Winnow Constitution

Winnow your feed: keep the grain, lose the chaff. Get the gist of any video, podcast,
article or paper before committing your time, and collect the bit worth keeping.

## Core Principles

### I. Spec-Driven Development

- Every feature MUST begin as a spec (`/speckit-specify`) describing user value and
  acceptance criteria, free of implementation detail.
- A plan (`/speckit-plan`) and task list (`/speckit-tasks`) MUST exist before
  implementation starts; code changes MUST trace back to a task.
- When implementation reveals the spec is wrong, the spec MUST be updated first, then
  the code. Specs are the source of truth, not an afterthought.

Rationale: keeps intent explicit and reviewable, and lets AI-assisted implementation
work from a stable, agreed target.

### II. Simplicity & YAGNI (Single User)

- Winnow is a personal app: each copy has one owner, one library and one taste. Designs
  MUST NOT introduce multi-tenancy, user accounts or per-user data partitioning until a
  spec requires it.
- The deployer MAY let other people in. They work in the owner's library, and their
  ratings shape the same taste. Separate access levels (read, contribute, administer)
  MUST NOT be built until a spec requires them.
- Prefer the fewest moving parts: one deployable app, one datastore, no message queues,
  microservices or external caches unless a spec demonstrates the need.
- Any added complexity (new service, dependency, abstraction layer) MUST be justified
  in the plan's Complexity Tracking section.
- Code SHOULD NOT preclude a later move to multiple users, but MUST NOT pay for it now.

Rationale: each copy serves one person, and whom else to let in is for whoever runs it to
decide; speculative generality costs more than a future refactor.

### III. Provider-Agnostic LLM Access

- All LLM calls MUST go through a single internal interface owned by Winnow. Feature
  code MUST NOT import a provider SDK or depend on provider-specific types directly.
- The provider, model and endpoint for each task (e.g. transcript summarisation,
  extraction, embedding) MUST be selectable via configuration, without code changes.
- The interface MUST support both direct provider APIs and proxies/gateways
  (e.g. an OpenAI-compatible endpoint, LiteLLM, OpenRouter). Adding a provider MUST
  require only a new adapter, not changes to feature code.
- Provider capability differences (context window, structured output, tool use,
  multimodal input) MUST be handled in adapters or explicit capability checks, never
  by silently degrading output.
- Each LLM call MUST record provider, model, token usage (where returned) and latency.
  If the provider or proxy response includes a cost, it MUST be logged as reported.
  Winnow MUST NOT estimate or compute costs itself (no price tables, no projections),
  and plans MUST NOT include cost estimates.

Rationale: models and prices change fast; lock-in to one vendor is the most likely
way this app goes stale.

### IV. Faithful Gists

- Summaries and extracted highlights MUST be grounded in the source content. Quotes
  MUST be verbatim from the source; the app MUST NOT present invented quotes,
  figures or claims as coming from the source.
- Every gist MUST link back to its source, and highlights SHOULD carry a precise
  locator where available (timestamp, page, section, paragraph).
- When content cannot be fully retrieved (paywall, missing transcript, truncation to
  fit a context window), the gist MUST say so rather than summarising partial content
  as if it were complete.
- Saved items MUST retain the original source reference and enough context to be
  re-verified later.
- The owner's taste MAY influence the verdict and the reason given for it. It MUST NOT
  change what the gist says the source contains.

Rationale: the whole point is to decide whether something is worth the user's time;
an unfaithful gist is worse than none.

### V. Tested Core, Faked Models

- All production code MUST be covered by automated tests, written alongside or before
  the code. This includes backend logic (ingestion, parsing, chunking, prompt assembly,
  response parsing, persistence), API endpoints and UI behaviour. A task is not done
  until its tests exist and pass.
- Every spec acceptance criterion MUST map to at least one automated test.
- Untested code paths MUST be justified in the plan's Complexity Tracking section.
- The default test suite MUST NOT call live LLM providers or the network; it MUST use
  fakes/recorded fixtures behind the LLM interface (Principle III).
- Prompt or model changes that affect output quality SHOULD be checked against a small,
  versioned set of evaluation samples, run on demand rather than in the default suite.
- Each provider adapter MUST have contract tests verifying it satisfies the LLM
  interface, runnable against live APIs when credentials are present.

Rationale: fast, deterministic tests for the plumbing; deliberate, opt-in evaluation
for the non-deterministic parts.

### VI. Owner's Data, Owner's Secrets

- The user's collection (saved gists, highlights, notes) MUST be exportable in an open,
  human-readable format (e.g. Markdown or JSON). Export MAY be delivered by a dedicated
  later feature rather than alongside the features that create the data. Until it
  ships, every feature plan MUST confirm that its stored data stays exportable (no
  opaque or proprietary-only formats) and that export remains on the roadmap. Export has
  no deadline and does not block a tagged release.
- The owner's taste (ratings, reasons and anything learned from them) is the owner's data.
  The owner MUST be able to see, correct, reset and export it.
- The default taste MAY reflect the developer's general view of what is worth someone's
  time. The project MUST NOT reveal what the developer or any other real person watches,
  reads or rates, or the topics they follow, in the app, image, repository, commits or
  pull requests. The exception is what a person has made public themselves, such as a
  video in a bug report: it MAY be used to deal with that report, and for nothing else.
- Examples and evaluation samples MUST be chosen for their characteristics, never taken
  from a real person's library.
- API keys and other secrets MUST be supplied via Docker Swarm secrets (mounted files
  under `/run/secrets/`) or an equivalent dedicated secrets store. They MUST NOT be
  committed to the repository, baked into images, placed as plain values in stack or
  compose files, logged, or returned by any API or UI.
- The app MUST read secrets from files (e.g. a `*_FILE` setting pointing at the mounted
  secret). For local development only, secrets MAY come from an untracked, gitignored
  file; that path MUST NOT be used in deployed stacks.
- Source content and user data MUST be sent only to the LLM providers the user has
  configured, and only as much as the task requires. The one exception is a notification:
  it MAY go through the push service of a browser, for each device on which the owner has
  turned notifications on. They MUST be off until then. A notification MUST be encrypted
  end to end, so that the push service cannot read it, and MUST carry only what it shows
  and opens: which item it is about, its title, whether it is done or has failed, and the
  suggested verdict without its reason.
- Authentication is built in but optional, selected by configuration:
  - `none`: no app-level auth, for deployers who protect it another way (trusted
    network, reverse-proxy forward-auth). It MUST be an explicit opt-in, and the app
    MUST log a prominent warning at startup when it is active.
  - `forms`: a single local username and password. The password MUST be stored only as
    a strong hash, supplied as a secret; login attempts MUST be rate-limited.
  - `oidc`: any standards-compliant OpenID Connect provider, configured by issuer
    URL (discovery), client ID and client secret, using the authorization code flow with
    PKCE. The app MUST NOT contain IdP-specific code, and MUST restrict access to the
    configured allowed identity (e.g. subject or email), not any account the IdP holds.
- When auth is enabled, every UI route and API endpoint except health checks and the
  login flow MUST require it. Non-browser clients (CLI, bots) MUST authenticate with a
  revocable API token rather than the user's password.
- Sessions MUST use HttpOnly, SameSite cookies, marked Secure whenever the external
  scheme is HTTPS.

Rationale: it's personal reading data and paid API credentials; both deserve care
regardless of user count. What someone watches or reads says a lot about them, and test
data is an easy way for it to become public. Auth stays optional because deployers may
already protect the app at the network or proxy layer. A browser takes notifications only
from its maker's push service, so they cannot reach a closed app in any other way.

## Technical Constraints

- Delivery: a web application with a mobile-first design. UI MUST be designed and
  tested for small touch screens first, then progressively enhanced for larger
  screens. No feature may ship that is unusable on a phone-sized viewport.
- Deployment target: Docker Swarm. The app MUST ship as container image(s) and deploy
  as a Swarm stack defined by a stack file in the repository. Configuration comes from
  Swarm configs or non-secret environment values; secrets per Principle VI.
- Containers MUST expose health checks, run as a non-root user, and keep persistent
  data on named volumes so a redeploy does not lose the user's collection.
- The app serves plain HTTP and MUST NOT depend on a specific reverse proxy. It MUST
  work both directly over HTTP and behind any TLS-terminating proxy. It MUST trust
  `X-Forwarded-*` headers only from configured trusted proxies, and MUST support a
  configured external base URL for redirects and OIDC callbacks. Documentation MAY use
  Traefik as a worked example but MUST present it as one option.
- The repository is public. It MUST NOT contain deployment-specific details of any real
  environment: hostnames, domains, IP addresses, network layout, hosting provider or
  location, IdP instance URLs, or credentials. Examples MUST use placeholders (e.g.
  `winnow.example.com`).
- Content types in scope: video, podcast/audio, web articles and academic papers.
  Ingestion for each type MUST degrade gracefully (Principle IV) when a source cannot
  be fetched or transcribed.
- Long-running work (transcription, long-document summarisation) MUST NOT block the
  UI; the user MUST be able to see progress or status.
- The plan for any feature that calls an LLM MUST state which configurable task(s) it
  uses (Principle III); it MUST NOT include cost estimates.
- Specific language, framework and datastore choices are made in the plan for the first
  feature and recorded there; they are not fixed by this constitution.

## Development Workflow

- Work happens on feature branches created by the Spec Kit workflow; `main` MUST stay
  in a working state.
- Order of work: specify → clarify (as needed) → plan → tasks → analyze → implement.
- Every plan MUST include a Constitution Check confirming compliance with each
  principle, or documenting a justified exception in Complexity Tracking.
- Before merge: the default test suite passes, new and changed code is covered by
  tests (Principle V), linting/formatting passes, the container image builds, and
  every acceptance criterion in the spec is shown to pass by an automated test.
- Commits SHOULD be small and reference the task they implement.

## Governance

- This constitution supersedes other practices and conventions for Winnow. Where a spec,
  plan or task conflicts with it, the constitution wins until amended.
- Amendments are made via `/speckit-constitution`, recorded in this file with a version
  bump and an updated Last Amended date, and committed separately from feature work.
- Versioning follows semantic versioning:
  - MAJOR: a principle is removed or redefined in a backward-incompatible way.
  - MINOR: a principle or section is added or materially expanded.
  - PATCH: clarifications and wording fixes with no change in meaning.
- Compliance is checked at plan time (Constitution Check) and at review time; unjustified
  violations block merge.

**Version**: 1.5.0 | **Ratified**: 2026-11-23 | **Last Amended**: 2027-01-02

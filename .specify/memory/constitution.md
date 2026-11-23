<!--
Sync Impact Report
- Version change: (template) → 1.0.0
- Modified principles: n/a (initial ratification)
- Added principles:
  I. Spec-Driven Development
  II. Simplicity & YAGNI (Single User)
  III. Provider-Agnostic LLM Access
  IV. Faithful Gists
  V. Tested Core, Faked Models
  VI. Owner's Data, Owner's Secrets
- Added sections: Technical Constraints, Development Workflow, Governance
- Removed sections: none
- Pre-commit revision (same day, still 1.0.0): no cost estimation, only log
  provider-reported cost; full test coverage; secrets via Docker Swarm secrets;
  Docker Swarm deployment target; mobile-first design
- Templates: plan/spec/tasks templates read the constitution at runtime; no edits made
- Deferred TODOs: none
-->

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

- Winnow is a single-user application. Designs MUST NOT introduce multi-tenancy, user
  accounts, roles, sharing, or per-user data partitioning until a spec requires it.
- Prefer the fewest moving parts: one deployable app, one datastore, no message queues,
  microservices or external caches unless a spec demonstrates the need.
- Any added complexity (new service, dependency, abstraction layer) MUST be justified
  in the plan's Complexity Tracking section.
- Code SHOULD NOT preclude a later move to multiple users, but MUST NOT pay for it now.

Rationale: there is one user today; speculative generality costs more than a
future refactor.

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
  human-readable format (e.g. Markdown or JSON).
- API keys and other secrets MUST be supplied via Docker Swarm secrets (mounted files
  under `/run/secrets/`) or an equivalent dedicated secrets store. They MUST NOT be
  committed to the repository, baked into images, placed as plain values in stack or
  compose files, logged, or returned by any API or UI.
- The app MUST read secrets from files (e.g. a `*_FILE` setting pointing at the mounted
  secret). For local development only, secrets MAY come from an untracked, gitignored
  file; that path MUST NOT be used in deployed stacks.
- Source content and user data MUST be sent only to the LLM providers the user has
  configured, and only as much as the task requires.
- Any deployment reachable beyond localhost MUST be protected by authentication, even
  though there is a single user.

Rationale: it's personal reading data and paid API credentials; both deserve care
regardless of user count.

## Technical Constraints

- Delivery: a web application with a mobile-first design. UI MUST be designed and
  tested for small touch screens first, then progressively enhanced for larger
  screens. No feature may ship that is unusable on a phone-sized viewport.
- Deployment target: Docker Swarm. The app MUST ship as container image(s) and deploy
  as a Swarm stack defined by a stack file in the repository. Configuration comes from
  Swarm configs or non-secret environment values; secrets per Principle VI.
- Containers MUST expose health checks, run as a non-root user, and keep persistent
  data on named volumes so a redeploy does not lose the user's collection.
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

**Version**: 1.0.0 | **Ratified**: 2026-11-23 | **Last Amended**: 2026-11-23

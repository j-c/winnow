# Implementation Plan: Continuous Integration and Published Container Images

**Branch**: `002-ci-container-images` | **Date**: 2026-12-13 | **Spec**: [spec.md](./spec.md)

**Input**: Feature specification from `/specs/002-ci-container-images/spec.md`

## Summary

GitHub Actions runs one shared set of checks on every pull request, merge and version tag, and shows a test report on the run's page. After
a merge, the exact image that passed the smoke test is pushed to GitHub Container Registry under its commit, and `latest` moves forward. A
version tag adds a version to that same image. Twice a day a job looks for a newer `yt-dlp`; if there is one, it opens a pull request that
changes one line, waits for the checks, merges it and confirms that the image was published. The workflow files stay thin: the work is in
scripts that also run locally and have tests.

## Technical Context

**Language/Version**: GitHub Actions YAML, Bash, Python 3 (standard library only); C# / .NET 10 for the workflow tests

**Primary Dependencies**: `actions/checkout`, `setup-dotnet`, `upload-artifact`, `download-artifact` and `create-github-app-token`, pinned
to commit hashes; gitleaks and actionlint as pinned container images; Docker with buildx, as installed on the runner

**Storage**: GitHub Container Registry for images; 14-day GitHub artifacts for test results; 1 day for the image between jobs. No app data.

**Testing**: the existing xUnit suite; `unittest` for the scripts; YamlDotNet (already used by the tests) to check the workflow files;
recorded real runs, see [research R13](./research.md#r13-testing-the-pipeline)

**Target Platform**: `ubuntu-24.04` GitHub runners; `linux/amd64` images

**Project Type**: Delivery pipeline for the existing web application

**Performance Goals**: pull request result within 15 minutes (SC-001); image within 20 minutes of a merge (SC-002); a new `yt-dlp` release
within 25 hours (SC-007)

**Constraints**: no paid keys; no YouTube or model calls in the checks; pull requests get no secrets and no write access; public logs;
placeholders for anything that belongs to a deployment

**Scale/Scope**: one repository, one maintainer, a few pull requests a week

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-checked after Phase 1 design.*

| Principle | Status | How the plan complies |
|---|---|---|
| I. Spec-Driven Development | ✅ | Spec clarified and committed. Tasks follow. |
| II. Simplicity & YAGNI | ✅ | No new service and no change to the app. No third-party actions. The GitHub App and the Python scripts are justified below. |
| III. Provider-Agnostic LLM Access | ✅ | No model calls. Live adapter tests stay manual. |
| IV. Faithful Gists | ✅ | Not affected. |
| V. Tested Core, Faked Models | ⚠️ justified | Scripts have unit tests, and the rules in the workflow files have automated tests. What only GitHub can show is checked by recorded runs, see Complexity Tracking. The checks enforce this principle from now on. |
| VI. Owner's Data, Owner's Secrets | ✅ with a condition | The App's key is kept in a GitHub environment that only `main` can use. The image gets no secrets, and scan output is redacted. Stored data does not change and stays exportable; export stays on the roadmap. **Condition**: the rule "export MUST exist before the first tagged release" is amended, by the owner's decision of 2026-12-13, before the first version tag. No task in this feature creates a version tag before that. |
| Container image, Swarm, health check, non-root | ✅ | Same Dockerfile and stacks; the smoke test runs on every change. |
| Public repository hygiene | ✅ | Only the project's own public image name is real ([research R14](./research.md#r14-names-in-stacks-and-documentation)). `RepoHygieneTests` covers the new files. |
| Development Workflow | ✅ | The "before merge" list becomes automatic. The owner merges everything except the one-line `yt-dlp` change. |

**Post-design re-check**: still passes, with the same condition.

## Project Structure

### Documentation (this feature)

```text
specs/002-ci-container-images/
├── spec.md
├── plan.md              # this file
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── image.md         # tags, labels, what a deployer can rely on
│   └── workflows.md     # jobs, permissions, scripts, repository settings
├── checklists/
└── tasks.md             # /speckit-tasks
```

### Source Code (repository root)

```text
.github/workflows/
├── checks.yml                   # new
├── publish.yml                  # new
└── yt-dlp-update.yml            # new
scripts/
├── run-tests.sh                 # new: everything in "Build and tests"
├── coverage.sh                  # changed: TRX files, does not stop at the first failing project
├── secret-scan.sh               # new
├── build-image.sh               # new: one way to build, with labels
├── container-smoke-test.sh      # changed: uses build-image.sh, checks platform and labels
└── ci/
    ├── test_report.py           # new
    ├── publish_image.py         # new
    ├── ytdlp_update.py          # new
    └── tests/                   # new: unit tests for the three
tests/Winnow.Core.Tests/WorkflowTests.cs   # new, beside RepoHygieneTests.cs
Dockerfile                       # yt-dlp comment updated
deploy/                          # image name; advice to pin
docs/deployment.md               # deploy, pin, update, roll back, yt-dlp updates, private images
docs/releasing.md                # new: for the maintainer (settings, App, versions, undoing yt-dlp)
README.md                        # published image, local checks
```

**Structure Decision**: The pipeline sits beside the app and changes nothing in `src/`. Workflows hold order and permissions; `scripts/`
holds behaviour.

## Complexity Tracking

| Item | Why needed | Simpler alternative rejected because |
|---|---|---|
| A GitHub App for `yt-dlp` updates | The owner wants updates merged and published without them; GitHub's own token cannot do that ([research R11](./research.md#r11-identity-for-the-automatic-change)) | A personal token acts as the owner and has to be renewed |
| Python scripts in a .NET repository | They decide what is published and merged, so they need tests, and must run before anything is built | Shell inside workflow files can only be tested by pushing; `coverage.sh` already needs Python |
| Some acceptance scenarios have no automated test (real publishing, branch protection, Swarm deploy and rollback) | They depend on GitHub, the registry and a Swarm | Simulating GitHub proves little. Each is a step in [quickstart.md](./quickstart.md), recorded with a link to the run |

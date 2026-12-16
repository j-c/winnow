# Tasks: Continuous Integration and Published Container Images

**Input**: Design documents from `/specs/002-ci-container-images/`

**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md),
[contracts/](./contracts/), [quickstart.md](./quickstart.md)

**Tests**: Required by the constitution (Principle V). In each story they come first and must fail before the code is written.

**Format**: `[ID] [P?] [Story?] Description`. **[P]** can run in parallel (different files, no unfinished dependency). **(owner)** needs the
owner, on GitHub or on the Swarm. Field rules are cited as `data-model.md Entity.Field` and not repeated here.

## Status (updated 2026-12-16)

Complete: all tasks, T001 to T048. The published image runs on the owner's Swarm, the update and the rollback were tried there, and `v0.1.0`
is published. T048, added after completion, makes the updater wait until a `yt-dlp` release is 3 days old. What was validated, and the few
things that were not, is in [checklists/validation.md](./checklists/validation.md).

---

## Phase 1: Setup

- [X] T001 [P] Create the package `scripts/ci/` with `scripts/ci/tests/`, run by `python3 -m unittest discover -s scripts/ci/tests -t scripts/ci`; standard library only (research R1). Ignore `__pycache__/` in `.gitignore`
- [X] T002 [P] Add the existing `YamlDotNet` package to `tests/Winnow.Core.Tests/Winnow.Core.Tests.csproj` and create `tests/Winnow.Core.Tests/WorkflowTests.cs` with a helper that loads `.github/workflows/*.yml` through `RepoPaths.Root`
- [X] T003 [P] Look up the commit hash of each action's current release (`actions/checkout`, `setup-dotnet`, `upload-artifact`, `download-artifact`, `create-github-app-token`) and the digests of the gitleaks and actionlint images; record name, version and hash in a table at the end of `specs/002-ci-container-images/research.md`

---

## Phase 2: Foundational (blocks every story)

- [X] T004 Extend `scripts/container-smoke-test.sh` first, so that it fails: platform is `linux/amd64`; label `org.opencontainers.image.revision` is a 40-character commit; label `io.github.yt-dlp.version` equals `yt-dlp --version` in the container (`data-model.md Published image.Source commit`, `data-model.md Published image.yt-dlp version`, `data-model.md Published image.Platform`). Make it build through `scripts/build-image.sh` unless `SKIP_BUILD` is set
- [X] T005 Create `scripts/build-image.sh`: reads `YTDLP_VERSION` from the `Dockerfile`, builds with the options of research R7 and the labels of contracts/image.md, commit from `git rev-parse HEAD`; T004 then passes
- [X] T006 General rules in `tests/Winnow.Core.Tests/WorkflowTests.cs`, applied to every workflow file: top-level permissions are read-only contents; `pull_request_target` is absent; every `uses:` is local or an `actions/` action with a full commit hash; every job has a time limit and, unless it calls another workflow, runs on `ubuntu-24.04`; no `run:` contains `${{ github.event` or `${{ github.head_ref` (research R9)

**Checkpoint**: the image is built one way, with labels, and the workflow rules exist.

---

## Phase 3: User Story 1 - Every proposed change is checked (P1) 🎯 MVP

**Goal**: A pull request shows whether the change is safe to merge, with a readable test report. Nothing is published.

**Independent Test**: quickstart §1 and §2.

### Tests

- [X] T007 [P] [US1] `scripts/ci/tests/test_test_report.py` with small TRX samples in `scripts/ci/tests/data/`, covering `data-model.md Test report.Totals`, `data-model.md Test report.Failed test`, `data-model.md Test report.Skipped test`, `data-model.md Test report.Line coverage` and every reason to fail in `data-model.md Test report.Result`, missing coverage included. Also: error text cannot break out of its code block; output stays under 1 MiB with thousands of failures; a damaged TRX file fails with a clear message (research R3, R4)
- [X] T008 [P] [US1] In `tests/Winnow.Core.Tests/WorkflowTests.cs`: `checks.yml` starts only on `pull_request` and `workflow_call`; has the jobs of contracts/workflows.md under exactly those names; *All checks passed* needs all the others and runs always; a newer push cancels the older run for pull requests only; no job has write permission; the test results are kept also after a failure

### Implementation

- [X] T009 [US1] Write `scripts/ci/test_report.py`: Markdown to standard output and, when set, to `GITHUB_STEP_SUMMARY`; shows `data-model.md Test report.Totals`, `data-model.md Test report.Failed test`, `data-model.md Test report.Skipped test` and `data-model.md Test report.Line coverage`; exit code by the rules of `data-model.md Test report.Result`; T007 passes
- [X] T010 [US1] Change `scripts/coverage.sh`: write a TRX file per project, run every project even after one fails, still merge and print coverage, and exit non-zero at the end if a project failed or coverage is below the floor
- [X] T011 [US1] Create `scripts/run-tests.sh`: script tests, `scripts/coverage.sh`, browser tests with TRX into `TestResults/`, then the report; a failure in one part does not stop the next, and the exit code is non-zero if any part failed (depends on T009, T010)
- [X] T012 [P] [US1] Create `scripts/secret-scan.sh`: pinned gitleaks image, full history, `--redact`, repository mounted read-only (research R6)
- [X] T013 [US1] Create `.github/workflows/checks.yml` by contracts/workflows.md. *Build and tests*: PostgreSQL service, Chromium install, named steps for build and tests, artifact kept 14 days. *Formatting*: `scripts/lint.sh` (new: `dotnet format --verify-no-changes`, pinned actionlint, shellcheck). *Secret scan*: full history checkout. *Container image*: build, smoke test, and, only when asked by the caller, the saved image as an artifact kept 1 day (depends on T003, T005, T008, T011, T012)
- [X] T014 [US1] Run quickstart §1 locally: the good case, then without `WINNOW_TEST_POSTGRES`, then without Chromium; the last two must fail and name the skipped tests. Then with a temporary failing test in `tests/Winnow.Core.Tests`: the run must fail, and the report must still cover every project and name that test. Run actionlint on `.github/workflows/`. Record the results in `specs/002-ci-container-images/checklists/validation.md`

**Checkpoint**: every check works locally. Real runs follow in T038.

---

## Phase 4: User Story 2 - A merged change becomes an image (P1)

**Goal**: After a merge whose checks pass, the tested image is in the registry as `sha-<commit>` and `latest`.

**Independent Test**: quickstart §3, steps 1 to 3.

### Tests

- [X] T015 [P] [US2] `scripts/ci/tests/test_publish_image.py`, with Docker and Git replaced by fakes, for `publish` and `latest`: a new commit is pushed; an existing `sha-` tag is kept and the run succeeds; only "not found" counts as absent, any other lookup error stops without a push; an image whose commit label differs from the commit is refused; the repository name is lower-cased; `latest` goes to the newest commit on `main` that has an image, also when runs finish in the wrong order; `latest` fails clearly when no recent commit has one (`data-model.md Reference.May move`, `data-model.md Published image.Digest`, research R8)
- [X] T016 [P] [US2] In `tests/Winnow.Core.Tests/WorkflowTests.cs`: `publish.yml` starts only on pushes to `main`; *Publish* needs *Checks* and contains no build; `packages: write` appears only on *Publish* and *Latest*; *Publish* is grouped per commit and *Latest* in one group, neither cancelling a running job; *Published* runs always and fails unless *Checks* and *Publish* succeeded and *Latest* succeeded or was cancelled (research R8)

### Implementation

- [X] T017 [US2] Write the `publish` and `latest` commands of `scripts/ci/publish_image.py`, keeping `data-model.md Published image.Digest` and `data-model.md Reference.May move`; T015 passes
- [X] T018 [US2] Create `.github/workflows/publish.yml` by contracts/workflows.md, for `main` only (versions follow in T023): *Checks* calls `checks.yml` and asks for the image; *Publish* downloads, loads and pushes it; then *Latest* and *Published*. Login uses the built-in token through standard input (depends on T013, T016, T017)
- [X] T019 [US2] Try `publish_image.py` against a throwaway local registry as in quickstart §1 (publish twice, two commits in the wrong order); record in `specs/002-ci-container-images/checklists/validation.md`

**Checkpoint**: merging publishes.

---

## Phase 5: User Story 3 - Pin, trace and roll back (P2)

**Goal**: Versions are fixed names for images that already ran from `main`.

**Independent Test**: quickstart §3, steps 4 to 6.

### Tests

- [X] T020 [P] [US3] Extend `scripts/ci/tests/test_publish_image.py` for `validate` and versions: `v1.2.3` and `v1.0.0-rc.1` accepted; `vfoo`, `v1.2`, leading zeros and `+build` refused; a commit not on `main` refused; a version is added to the existing image of the commit without a push; with no image yet, the tested one is pushed under both tags; the same version on the same commit succeeds without a change; on another commit it fails and changes nothing (`data-model.md Reference.May move`)
- [X] T021 [P] [US3] In `tests/Winnow.Core.Tests/WorkflowTests.cs`: `publish.yml` also starts on `v*` tags and on nothing else; *Checks* and *Publish* need *Validate*; *Latest* runs only for `main`; *Published* also needs *Validate* and accepts a skipped *Latest* only for a version tag

### Implementation

- [X] T022 [US3] Add `validate` and version handling to `scripts/ci/publish_image.py`, keeping `data-model.md Reference.May move`; T020 passes
- [X] T023 [US3] Add the `v*` trigger, *Validate* and the version path to `.github/workflows/publish.yml`, with the history it needs to find the commit on `main` (depends on T018, T022)
- [X] T024 [US3] Repeat T019 with versions, including the refused second commit; compare digests; record in `specs/002-ci-container-images/checklists/validation.md`

**Checkpoint**: versions work against a local registry. No real version tag before T046.

---

## Phase 6: User Story 4 - Caption downloads keep working (P2)

**Goal**: A newer `yt-dlp` is checked, merged and published without the owner.

**Independent Test**: quickstart §4.

### Tests

- [X] T025 [P] [US4] `scripts/ci/tests/test_ytdlp_update.py`, with GitHub faked and Git run on temporary repositories, covering every branch of the diagram in `data-model.md` ("`yt-dlp` release"): bad name, missing files, not newer, held before and reverted, closed pull request, open pull request replaced by a newer release, checks fail, checks never appear, time-out, branch changed by someone else before the merge, merged but publishing fails. The proposed commit changes exactly one line of `Dockerfile`; otherwise nothing is pushed
- [X] T026 [P] [US4] In `tests/Winnow.Core.Tests/WorkflowTests.cs`: `yt-dlp-update.yml` starts only on a schedule (twice a day) and by hand; uses the environment `yt-dlp-update`; the App's key is used only in the token step; the token is limited to this repository; two runs cannot overlap

### Implementation

- [X] T027 [US4] Write `scripts/ci/ytdlp_update.py` by research R10: expected check names are constants that match contracts/workflows.md; merges with the exact commit it created; T025 passes
- [X] T028 [US4] Create `.github/workflows/yt-dlp-update.yml`: full history, App token, the script, an outcome in the job summary, and a clear message when the App's settings are missing (depends on T026, T027)
- [X] T029 [US4] Reword the `yt-dlp` comment in `Dockerfile`: the version is updated automatically, keep the `ARG` on one line, how to undo. Leave the version at 2026.10.26 so that the first real run has work to do

**Checkpoint**: the update is ready; its first real run is T045.

---

## Phase 7: User Story 5 - Deploy and update from the documentation (P3)

**Goal**: Someone who does not know the code can deploy, pin, update and roll back.

**Independent Test**: quickstart §3, step 3, following only the documentation.

- [X] T030 [US5] In `tests/Winnow.Core.Tests/WorkflowTests.cs`: no file in `deploy/`, `docs/` or `README.md` mentions `ghcr.io/example`, and the image name in both stacks is `ghcr.io/j-c/winnow:latest`
- [X] T031 [P] [US5] Update `deploy/stack.yml` and `deploy/examples/postgres/stack.yml`: the real image name with the tag `latest`, and a comment that recommends pinning an exact one (research R14)
- [X] T032 [P] [US5] Rewrite the image parts of `docs/deployment.md`: deploy from the published image without a login; pin by commit, version or digest; find an image's commit; update; roll back, with a backup of the data first, because an older image may not run on a database that a newer one has changed; `yt-dlp` updates are not tested against YouTube, how to recognise a bad one and what to do; private images with `docker login` and `--with-registry-auth`
- [X] T033 [P] [US5] Create `docs/releasing.md` for the maintainer: repository settings, the GitHub App step by step (Client ID, key in the environment, never in the repository), tagging a version, undoing or declining a `yt-dlp` release, running failed checks again (after a day, re-run all jobs, because the built image is kept for one day only), what to do when GitHub has paused the schedule
- [X] T034 [P] [US5] Update `README.md`: run from the published image, the local check commands, links to both documents

---

## Phase 8: Polish, pull request and real checks (no owner needed)

Approved by the owner on 2026-12-13: commit after each phase, push this branch, open its pull request, and the seven throwaway pull
requests and two temporary tags of T039. Not approved: merging anything, or changing repository settings.

- [X] T035 Run everything in quickstart §1 again, plus `docker stack config` on both stacks; check that all new files pass `RepoHygieneTests`
- [X] T036 Map each acceptance scenario in `specs/002-ci-container-images/spec.md` to its test or quickstart step, in a table in `specs/002-ci-container-images/checklists/validation.md`
- [X] T037 Push the branch and open the pull request, with the owner's steps (T040 to T046) as a checklist in its description. If GitHub refuses the workflow files, report which token permission is missing and stop
- [X] T038 [US1] Confirm the good run on the feature's own pull request, its report and its duration (SC-001); fix what only GitHub shows; record in `specs/002-ci-container-images/checklists/validation.md`
- [X] T039 [US1] Open the seven throwaway pull requests of quickstart §2, record which check failed in each, then close them and delete their branches. Use a made-up key, never a real one. Then push the two refused tags of quickstart §2, confirm that both runs fail in *Validate*, and delete the tags

**Checkpoint**: everything that can be shown before the merge has been shown and recorded. Hand over to the owner.

---

## Phase 9: The owner's part, in one sitting

In this order; the steps are written out in `docs/releasing.md` and `docs/deployment.md`. Nothing here waits for anyone else, only for GitHub
to finish a run (up to 20 minutes after T043 and up to 40 minutes after starting T045).

- [X] T040 **(owner)** Review the pull request, then make the repository public
- [X] T041 **(owner)** Add the rules for `main` and `v*` tags from `specs/002-ci-container-images/contracts/workflows.md`
- [X] T042 **(owner)** Create the environment `yt-dlp-update`, limited to `main`, with the Client ID and the App's key, by `docs/releasing.md`
- [X] T043 [US2] **(owner)** Merge. When the image is published, make the package public
- [X] T044 [US5] **(owner)** Deploy the image on the Swarm, pinned to its commit, following only `docs/deployment.md` (SC-006)
- [X] T045 [US4] **(owner)** Start the `yt-dlp` update by hand. It merges and publishes by itself, which gives the second image: update the Swarm to it, then roll back, and note how long the rollback took (SC-005)
- [X] T046 [US3] **(owner)** Tag `v0.1.0` on the newest commit of `main`

## Phase 10: Record the results (no owner needed until the last merge)

- [X] T047 From the runs and the registry, confirm publishing within 20 minutes (SC-002), a pull without a login, the commit of each image (SC-004), the `yt-dlp` update, a later scheduled run that finds nothing to do, and equal digests for `0.1.0` and its commit. Add the owner's results from T044 and T045. Complete `specs/002-ci-container-images/checklists/validation.md` and the Status section here, including what was not validated, set the spec's status, and open a pull request for the owner to merge

## Phase 11: After completion

- [X] T048 [US4] Adopt a `yt-dlp` release only once it is 3 days old, unless the owner starts the update by hand and skips the wait (spec clarification 2026-12-16, FR-023, SC-007, research R10). Tests first in `scripts/ci/tests/test_ytdlp_update.py` and `tests/Winnow.Core.Tests/WorkflowTests.cs`; then `scripts/ci/ytdlp_update.py`, `.github/workflows/yt-dlp-update.yml`, `docs/releasing.md` and `docs/deployment.md`

---

## Dependencies & Execution Order

```text
Setup (T001-T003) → Foundational (T004-T006) → US1 → US2 → US3
                                                 └──→ US4 (its script needs only T001)
US5: texts after US2 and US4 are settled
T035 → T036 → T037 → T038 → T039 → owner: T040 → T041 → T042 → T043 → T044 → T045 → T046 → T047
```

- US1 stands alone. US2 needs the checks of US1. US3 extends the files of US2. US4 needs US1 and US2 to run for real.
- Tasks that change `WorkflowTests.cs` (T002, T006, T008, T016, T021, T026, T030) share one file, so they run one after another even where
  they are marked [P] against the other tasks of their phase.
- The real runs of US2 to US5 come after the merge, because GitHub starts those workflows only from `main`. The branch for recording
  results after the merge is a new one; the owner merges that too.

## Parallel Examples

- Setup: T001, T002 and T003.
- US1: T007 with T008, and T012 with T009.
- US2: T015 with T016. US3: T020 with T021. US4: T025 with T026.
- US5: T031, T032, T033 and T034.

## Implementation Strategy

1. **MVP**: Phases 1 to 3. Pull requests are checked; useful even if nothing else ships.
2. **Publishing**: Phases 4 and 5, tried against a local registry.
3. **Updates and documentation**: Phases 6 and 7.
4. **One pull request** for all of it, checked for real before the owner is involved.
5. **The owner's part** in one sitting, then a small pull request with the recorded results.

Commit after each phase or logical group.

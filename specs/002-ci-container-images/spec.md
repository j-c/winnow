# Feature Specification: Continuous Integration and Published Container Images

**Feature Branch**: `002-ci-container-images`

**Created**: 2026-12-13

**Status**: Implemented (2026-12-14); amended 2026-12-16 (a 3-day wait before a `yt-dlp` release is adopted, T048) and 2027-01-01
(`latest` is the newest version, `dev` the newest build); see
[checklists/validation.md](./checklists/validation.md)

**Input**: User description: "Continuous integration and published container images. Winnow's container image is built by hand
today, and nothing runs on pull requests. GitHub should check every change and publish the image, so a Docker Swarm can pull it."

## Clarifications

### Session 2026-12-13

- Q: How should Winnow handle new `yt-dlp` versions? → A: In this feature, automatically: a newer release is adopted and published
  without the owner when every check passes.
- Q: May that change reach `main` without the owner merging it? → A: Yes, but only a change that touches nothing except the `yt-dlp`
  version. Every other change is merged by the owner.
- Q: When does the repository become public? → A: After the workflows are built and reviewed, and before the first image is published.
- Q: The constitution requires export before the first tagged release. How do version tags fit? → A: Export stays on the roadmap
  without a deadline and blocks no version. The constitution is amended first, in a separate commit.
- Q: Which image does `latest` give? → A: The newest one published from `main`, including automatic `yt-dlp` updates (changed on
  2027-01-01, see below). Version and
  commit references never move, and the documentation recommends pinning one of them.
- Q: Are images rebuilt on a schedule when Winnow has not changed? → A: No. Fixes to the base system arrive with the next merge or
  `yt-dlp` update.
- Q: What do the test runs leave behind? → A: A test report for every run, passed or failed, readable on GitHub.

### Session 2026-12-16

- Q: Is a new `yt-dlp` release adopted as soon as it appears? → A: No, only once it is 3 days old, so that a release taken over by an
  attacker is likely to be found and withdrawn first. The owner can skip the wait when starting the update by hand. The images keep
  `yt-dlp` inside; running it as a separate service may be a later spec, which would keep an image with `yt-dlp` inside for those who
  accept the risk.

### Session 2027-01-01

- Q: Which images do the moving tags give? → A: `latest` gives the newest released version, which is one with a version tag. The new `dev`
  gives the newest image published from `main`, as `latest` did before. So an automatic `yt-dlp` update is in `dev` at once, and in
  `latest` with the next version.

## User Scenarios & Testing *(mandatory)*

"The owner" is the one person who develops, merges and deploys Winnow.

### User Story 1 - Every proposed change is checked (Priority: P1)

The owner opens a pull request and, without doing anything else, sees whether the change is safe to merge: it builds, the tests
pass, formatting and test coverage meet the project's rules, no secret was committed, and the container image builds and starts.

**Why this priority**: Publishing is only safe if the checks behind it can be trusted. It is useful alone, even if nothing is
published.

**Independent Test**: Open one pull request with a good change and others that each break one rule; compare the results.

**Acceptance Scenarios**:

1. **Given** a pull request whose change meets every rule, **When** the checks finish, **Then** the pull request shows that all
   passed and nothing has been published.
2. **Given** a pull request that breaks exactly one rule (build, a test, formatting, the coverage floor, a committed secret, or an
   image that does not start correctly), **When** the checks finish, **Then** the pull request shows a failure and names the check.
3. **Given** the database or browser tests cannot run in the checking environment, **When** the checks finish, **Then** the result is
   a failure, not a pass with skipped tests.
4. **Given** a new commit is pushed to an open pull request, **When** the checks finish, **Then** the result shown is for that commit.
5. **Given** a check run in which some tests failed and some were skipped, **When** the owner opens its test report from the pull
   request, **Then** they see the totals, each failed test with its error, each skipped test with its reason, and the coverage.

---

### User Story 2 - A merged change becomes an image the Swarm can pull (Priority: P1)

The owner merges a pull request. The same checks run on the merged code and, if all pass, the image appears in the container
registry. The owner points the Swarm at it and no longer builds images by hand.

**Why this priority**: This is the reason for the feature.

**Independent Test**: Merge a change, wait for the image, and deploy it on a Swarm node that has no copy of the source code.

**Acceptance Scenarios**:

1. **Given** a merge to `main`, **When** every check passes, **Then** an image built from that commit is in the registry and is the
   same image that passed the start-up checks.
2. **Given** a merge to `main`, **When** any check fails, **Then** nothing is published and existing images are unchanged.
3. **Given** a published image and the documented stack, **When** the owner deploys it, **Then** Winnow starts and reports healthy.

---

### User Story 3 - Pin, trace and roll back (Priority: P2)

The owner pins the Swarm to one exact image, so that nothing changes until they choose. When an update misbehaves they go back to
the previous image. For any image, they can find the commit it was built from.

**Why this priority**: Makes updates low-risk, but needs published images first.

**Independent Test**: Deploy one image, update to a newer one, roll back, and look up the commit of each.

**Acceptance Scenarios**:

1. **Given** any published image, **When** the owner inspects it, **Then** they can read the exact source commit.
2. **Given** a Swarm pinned to an exact image, **When** newer images are published, **Then** the pinned reference still gives the same
   image.
3. **Given** an update that misbehaves, **When** the owner follows the documented rollback, **Then** the earlier image runs again.
4. **Given** a version tag on a commit of `main`, **When** every check has passed for that commit, **Then** the image is published under that
   version.
5. **Given** a version that has already been published, **When** the same version is submitted again, **Then** the existing image is
   not replaced.

---

### User Story 4 - Caption downloads keep working when YouTube changes (Priority: P2)

Winnow reads captions with `yt-dlp`, and each image holds one fixed version of it. When YouTube changes, that version can stop
working even though Winnow has not changed. When a newer `yt-dlp` release is 3 days old, an image that holds it appears in the registry
without the owner doing anything. The owner decides when the Swarm uses it.

**Why this priority**: Without it a published image can quietly stop doing its main job.

**Independent Test**: Set the recorded version to an older release, let the check run, and confirm that a new image with the newest
release is published and that the change is visible in the history of `main`.

**Acceptance Scenarios**:

1. **Given** a `yt-dlp` release newer than the recorded one and at least 3 days old, **When** the daily check runs and every check passes,
   **Then** the new version is recorded on `main` and an image that holds it is published, with no action by the owner.
2. **Given** a newer release with which any check fails, **When** the checks finish, **Then** `main` and the published images are
   unchanged, the proposed change stays open, and the owner is notified.
3. **Given** no newer release, **When** the daily check runs, **Then** nothing is changed or published.
4. **Given** a published `yt-dlp` update that turns out not to work, **When** the owner undoes it on `main`, **Then** the same release
   is not adopted again automatically.
5. **Given** an open proposed update, **When** the owner closes it without merging, **Then** the same release is not proposed again.
6. **Given** a newer release that is less than 3 days old, **When** the daily check runs, **Then** nothing changes and the run says when
   the release will be adopted; **When** the owner starts the check by hand and skips the wait, **Then** it is adopted as in scenario 1.

---

### User Story 5 - Deploy and update from the documentation (Priority: P3)

Someone with a Swarm and no knowledge of the code deploys Winnow from the published image, updates it, pins it and rolls it back by
following the documentation.

**Why this priority**: The owner can manage without it for a while; later deployers cannot.

**Independent Test**: Follow the documentation from start to finish on a clean Swarm node.

**Acceptance Scenarios**:

1. **Given** the documentation and a clean Swarm, **When** the reader follows it, **Then** they can deploy, update, pin and roll back
   without building an image.
2. **Given** a Swarm with no registry login, **When** the reader follows the documentation, **Then** the image is pulled.

### Edge Cases

- Two changes are merged close together: `dev` must not end up on the older one.
- A change is merged while a version is being published: `latest` must still end up on that version, and `dev` on the change.
- A check fails for an outside reason, such as an unreachable download or a newly announced vulnerability in a dependency: nothing is
  published, and the owner can run the checks again without a new commit.
- A version tag is put on a commit that is not on `main`, or is not a valid version: nothing is published.
- A pull request comes from a stranger's copy of the repository: the checks must not give it secrets or the ability to publish.
- The place where `yt-dlp` releases are listed cannot be reached, or a listed release is incomplete: nothing changes, and the next daily
  check tries again.
- A still newer `yt-dlp` is released while an earlier update is open: only the newest one is proposed.
- A newer `yt-dlp` is released while another waits to be 3 days old: the newer one is adopted once it is 3 days old.
- A release is withdrawn before it is 3 days old: it is never proposed.
- An automatic change touches anything besides the `yt-dlp` version: it is not merged automatically.
- Publishing is interrupted: no reference may point to an incomplete image.
- An older image is started on data that a newer image has already changed: the documentation says what to expect.

## Requirements *(mandatory)*

### Functional Requirements

**Checks**

- **FR-001**: Every pull request and every merge to `main` MUST run the same checks: build, all default tests, formatting, the project's
  coverage floor, a secret scan, and building and start-up testing the container image. So MUST a version tag, unless the image of its commit
  is already published and so has passed them (changed 2026-12-28).
- **FR-002**: The default tests MUST include the PostgreSQL tests and the browser tests. If either group does not actually run, the
  checks MUST fail.
- **FR-003**: The secret scan MUST cover every commit in the change, not only the final state of the files.
- **FR-004**: Each failed check MUST be identifiable by name from the pull request, with enough output to find the cause.
- **FR-005**: Every check run that gets as far as the tests MUST produce a test report, whether they pass or fail. It MUST show the
  number of tests passed, failed and skipped, each failed test with its error, each skipped test with its reason, and the line
  coverage against the floor. It MUST be readable on GitHub without downloading anything or searching the logs.
- **FR-006**: The checks MUST NOT call a live model provider or YouTube, and MUST NOT need paid keys.
- **FR-007**: The owner MUST be able to run the same checks locally with scripts or commands from the repository.
- **FR-008**: The owner MUST be able to re-run the checks without a new commit.

**Publishing**

- **FR-009**: Pull requests MUST NOT publish anything.
- **FR-010**: A merge to `main` MUST publish an image when every check passes, and MUST NOT publish when any check fails.
- **FR-011**: A valid version tag on a commit of `main` MUST publish an image under that version when every check has passed for that commit.
  If the commit's image is already published, that image MUST get the version, without another build. The version MAY be written into it, but no file
  may change (since 2026-12-31). Any other tag MUST publish nothing.
- **FR-012**: The image that is published MUST be the one that passed the start-up test, not a later rebuild.
- **FR-013**: Images MUST be published for amd64 only.
- **FR-014**: Permission to publish MUST be limited to the publishing step and MUST NOT be available to pull requests.
- **FR-015**: Published images, logs of the checks and other public output MUST NOT contain secrets or details of a real deployment.
- **FR-016**: Each published image MUST be built on the base system that is current at that time, so that it has the latest security
  fixes of that base.

**Identity and rollback**

- **FR-017**: Every published image MUST carry the exact source commit it was built from.
- **FR-018**: Every published image MUST have at least one exact reference that always gives that same image.
- **FR-019**: A published version or commit reference MUST NOT be moved to another image.
- **FR-020**: `dev` MUST always give the image of the newest commit of `main` that was published, and `latest` the image of the highest
  version that was published (changed 2027-01-01). A pre-release such as `v1.2.3-rc.1` MUST NOT become `latest`. Neither may move back to an
  older commit or a lower version.
- **FR-021**: Published images MUST NOT be deleted automatically.

**`yt-dlp` updates**

- **FR-022**: A check for a newer stable `yt-dlp` release MUST run at least daily, and the owner MUST be able to start it by hand.
- **FR-023**: A newer release MUST be proposed once it is 3 days old, as a change that goes through every check in FR-001, and MUST be
  merged and published without the owner when all of them pass. When the owner starts the check by hand, they MUST be able to skip the
  wait.
- **FR-024**: Only a change limited to the recorded `yt-dlp` version may be merged automatically. Every other change MUST be merged by
  the owner.
- **FR-025**: The owner MUST be notified when an automatic update fails its checks or the daily check itself fails.
- **FR-026**: A release the owner has undone, or declined by closing its proposed change, MUST NOT be adopted again automatically; a later release may be.
- **FR-027**: The downloaded `yt-dlp` MUST be verified against the checksum published with its release.

**Documentation**

- **FR-028**: The documentation MUST explain how to deploy from a published image, choose and pin an exact one, update, roll back,
  and find an image's commit, including the effect of a rollback on stored data.
- **FR-029**: The documentation MUST explain how to pull without a login, and what to change if the images are kept private.
- **FR-030**: The documentation MUST say that a `yt-dlp` update is published without a test against YouTube, and how to recognise and
  undo a bad one.
- **FR-031**: Files in the repository MUST use placeholders for anything that belongs to a real deployment.

### Key Entities

- **Check run**: the result of all checks for one commit, with a pass or fail per check and a test report.
- **Published image**: a container image in the registry, with its source commit, the `yt-dlp` version it holds and its references.
- **Reference**: a name for a published image. Version and commit references never move; `latest` and `dev` do.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: The owner sees a complete result within 15 minutes of opening or updating a pull request.
- **SC-002**: After a merge that passes, the image can be pulled within 20 minutes, with no manual step.
- **SC-003**: Breaking each of the checks in turn is caught every time, and nothing is published in any of those cases.
- **SC-004**: For every published image, the owner can name the source commit within 1 minute.
- **SC-005**: The owner can roll back to the previous image within 5 minutes by following the documentation.
- **SC-006**: A deployment made only from the documentation and a published image reaches a healthy state without building anything.
- **SC-007**: An image with a new `yt-dlp` release that passes the checks can be pulled within 25 hours after the release is 3 days
  old, with no action by the owner.

## Assumptions

- Images go to GitHub Container Registry, and the checks run on GitHub, as the owner asked.
- "All default tests" are the tests that run today without keys. Live model tests and evals stay manual.
- The existing scripts for coverage and the container start-up test, the existing secret-scan settings and the existing stacks are
  reused.
- The start-up test shows that the image starts and holds `yt-dlp`. It does not show that YouTube accepts that version.
- The owner makes the repository and the image public; the checks cannot do that. A scan of the full history on 2026-12-13 found no
  secrets. Once public, the repository can require passing checks before a merge.
- The Swarm does not update by itself, so an automatic `yt-dlp` update reaches a running Winnow only when the owner deploys it.
- **Dependency**: the constitution (Principle VI) was amended on 2026-12-13 (version 1.3.0), so export no longer has to exist before a version tag.
- A version is a semantic version, such as `1.2.3`.
- Some behaviour, such as publishing after a merge, can only be shown by real runs. The plan will say how each acceptance scenario is
  checked and justify any that has no automated test, as the constitution requires.

## Out of Scope

- Deploying to the Swarm automatically.
- Live model tests or evals in the checks.
- Images for ARM.
- New app features.
- Rebuilding images on a schedule. To get base fixes sooner, the owner merges a new commit, which may be empty, so that each commit
  keeps one image.

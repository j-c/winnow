# Research: Continuous Integration and Published Container Images

Facts marked *checked* were tried in the sandbox on 2026-12-13. Facts about GitHub come from its documentation on the same day.

## R1. Where the logic lives

**Decision**: Three thin workflow files call scripts in the repository. Decisions (what to publish, whether a skip is allowed, whether to
adopt a `yt-dlp` release) are in Python files that use only the standard library and have unit tests. Steps that only run a tool stay in
shell.

**Rationale**: The owner can run the same checks locally (FR-007). Logic inside workflow files can only be tested by pushing.
`scripts/coverage.sh` already needs Python, and GitHub's runners have it.

**Alternatives**: Marketplace actions for reports, tagging and dependency updates: less code, but each is third-party code running next to
publishing rights. C# tools: would need a build before any check can run.

## R2. Jobs and required check

**Decision**: `checks.yml` has the jobs *Formatting*, *Build and tests*, *Secret scan* and *Container image*, and a last job, *All checks
passed*, that runs always and fails unless the other four succeeded. `publish.yml` calls the same file, so pull requests, merges and
version tags cannot drift apart (FR-001). Branch protection requires only *All checks passed*.

**Changed 2026-12-28**: a version tag no longer runs the checks when the image of its commit is published. They built an image that was then
thrown away, because the version goes to the published one; they took 20 minutes, and one failed browser test held up a version of an image
that had passed. A separate job adds the version, so that *Publish* still has no condition that could let it run after a failed check.

**Rationale**: GitHub counts a skipped job as successful, so the last job must look at the results itself. One required name means the
repository settings do not change when a check is added.

**Size**: *checked* on 2 cores: solution build 34 s, tests with coverage 1 min 39 s, browser tests 54 s, formatting 49 s. With tool
downloads this should fit well inside the 15 minutes of SC-001. Real runs must confirm it.

## R3. Test report

**Decision**: Each test project writes a TRX file (`--report-xunit-trx`, built into xUnit v3). `scripts/ci/test_report.py` turns them and
the coverage result into Markdown, written to the job summary. TRX files and the HTML coverage report are also kept as an artifact for 14
days.

**Rationale**: The job summary is one click from the pull request and needs no write permission, so it also works for pull requests from
forks, which get a read-only token. *Checked*: the TRX holds each skipped test's reason. A summary may be at most 1 MiB per step, so
long errors are shortened and the total is capped; the artifact has everything.

**Alternatives**: A report action that creates its own check or a comment: needs write permission, which forks do not get.

**Consequence**: `scripts/coverage.sh` stops at the first failing project today. It must run them all, then fail, or the report would be
incomplete.

## R4. Tests that must not be skipped

**Decision**: The report script fails the job when a test is skipped for a reason that is not on a short list, when an expected project has
no report, or when no PostgreSQL or no browser test passed. The list has two reasons: live model tests, and the one adapter case that does
not apply to a provider.

**Rationale**: An allowlist also catches future silent skips. *Checked*: without PostgreSQL there are 28 skips (25 PostgreSQL, 2 live, 1
adapter case); with it, 1 remains in the default run, plus the live tests if they are not filtered out.

**Alternatives**: xUnit's "fail on skips" option: it would also fail the allowed ones.

## R5. PostgreSQL and browser

**Decision**: `postgres:17-alpine` as a service container with a throwaway password, and
`playwright.ps1 install --with-deps chromium` after the build. Runner `ubuntu-24.04`, named exactly rather than `latest`.

## R6. Secret scan

**Decision**: The official gitleaks container image, pinned by version and digest, run by `scripts/secret-scan.sh` over the full history
of the checked-out commit with `--redact`.

**Rationale**: The full history takes 2 s (*checked*, 19 commits) and always includes every commit of the change (FR-003). The existing
`.gitleaks.toml` is picked up. `--redact` matters because the logs are public.

**Alternatives**: `gitleaks-action`: needs a licence key for organisations and adds third-party code for no gain.

## R7. Publishing the image that was tested

**Decision**: The *Container image* job builds once with `scripts/build-image.sh` and runs the smoke test on the result. When called from
`publish.yml` it saves that image as an artifact. The publish job loads and pushes it. It never builds.

**Rationale**: FR-012. *Checked*: an image pushed to a registry has the same digest as the local one. The saved file is 171 MB.

**Build options**: `--pull` so that the base image is current (FR-016; the runners start without a build cache, so its packages are too), `--platform linux/amd64`, and no
provenance entry so that the registry shows one platform.

**Alternatives**: Pushing to a temporary tag and promoting it: publishes an image before it has passed.

## R8. Tags

**Decision**: See [contracts/image.md](./contracts/image.md). A merge publishes `sha-<full commit>` and moves `dev` (until 2027-01-02: `latest`). A Git tag
`v1.2.3` runs all checks and then adds the tag `v1.2.3` (until 2026-12-24: `1.2.3`) to the commit's existing image. If that commit has no image yet, the image just
tested is pushed under both.

**Rationale**: One image per commit, so a version is exactly what already ran from `main`. *Checked*: adding a tag with
`docker buildx imagetools create --prefer-index=false` keeps the digest. Without that option buildx may wrap the image in a new index with
another digest, so the script compares digests afterwards.

**Changed on 2026-12-31**: a version is written into the image (`scripts/ci/version/Dockerfile`), because Winnow shows it and the image is built before it has
one. That adds only an environment variable and a label, takes a second, and gives the image a digest of its own. Instead of the digest the script
compares the layers with those of the commit's image, before it pushes and again in the registry. A number kept in the repository was the alternative:
it has to be raised before each version, and forgetting it costs a pull request and two runs of every check.

**Never moving a tag**: before a push the script looks the tag up. Only an explicit "not found" counts as absent; a network or login
error stops the job. An existing `sha-` tag is kept and the job goes on, so a run can be repeated. An existing version that points to
another commit fails the job.

**Moving tags safely**: the last job looks for the newest commit on `main` that has an image and points `dev` at it, instead of
using its own commit. It runs one at a time, so the order in which merges finish does not matter. Publishing itself is grouped per commit,
not globally, because GitHub keeps only one waiting run per group and would drop a merge. For *Moving tags* that is harmless: a cancelled job
was replaced by a newer one that does the same work, so *Published* accepts it.

**Changed on 2027-01-01**: `latest` is what most people take without thinking about it, so it now gives the newest version, and `dev` the newest build.
The same job moves both after a merge and after a version, so a job that is replaced loses nothing. It takes the highest version that has an image,
not the one that was tagged last: the result is the same whichever run finishes last, and a version whose image is not there yet is left to its own run.
The price is that a `yt-dlp` update reaches `latest` only with the next version. A version made by itself for
each update would avoid that, and is not part of this change.

## R9. Permissions

**Decision**: Every workflow starts with read-only contents. Only the publishing and `latest` jobs get `packages: write`, and they exist
only in `publish.yml`, which no pull request starts. `pull_request_target` is not used. Actions come only from GitHub's own `actions/`
organisation and are pinned to full commit hashes. Untrusted text, such as branch names and release names, reaches scripts only through
environment variables.

**Alternatives**: `docker/*` actions: the runner already has Docker and buildx, so they add nothing here.

## R10. Adopting `yt-dlp` releases

**Decision**: `yt-dlp-update.yml` runs twice a day and by hand. `scripts/ci/ytdlp_update.py`:

1. reads the newest stable release and checks that its name looks like a `yt-dlp` version, that the Linux file and checksums exist, and
   that it has a publication time;
2. stops if it is not newer than the `YTDLP_VERSION` in the Dockerfile, if `main` ever held it before, or if a pull request for it was
   closed without merging; then waits, with a run that passes and says until when, while the release is less than 3 days old, unless
   the owner started the run by hand and skipped the wait (added 2026-12-16);
3. recreates the branch `automation/yt-dlp` from the current `main` with one commit that changes only that line, and opens or updates one
   pull request;
4. waits for *All checks passed* on exactly that commit, then merges exactly that commit;
5. waits for the publish run of the merge, and fails if it fails.

**Rationale**: "`main` held it before" answers FR-026 from Git history, with nothing extra to maintain: reverting the merge is enough.
Recreating the branch each time picks up changes on `main`, retries outside failures, and leaves at most one open pull request. Because the
job itself waits, every kind of failure ends as one failed scheduled run. Merging from the job, not with GitHub's auto-merge, means a
missing branch protection rule cannot let an unchecked change in. Twice a day keeps SC-007 (25 hours) safe when GitHub starts a run late.
The 3-day wait gives the `yt-dlp` project and its users time to find and withdraw a release that was taken over: such releases have
usually been found within hours or days, and the release that GitHub marks as latest is then an earlier one. The wait applies to that
latest release, not to the newest release that is old enough: simpler, and releases less than 3 days apart only delay an update, which the
owner can force.

**Alternatives**: Renovate can update a Dockerfile argument, but is a much wider tool with its own access to the repository. Dependabot
does not update Dockerfile arguments.

**Limits**: The checksum comes from the same release as the file, so it protects against a damaged download, not against a compromised
`yt-dlp` project. The wait lowers that risk without removing it: a bad release found after 3 days, or adopted by skipping the wait, runs
inside the Winnow container with access to its secrets and data. GitHub pauses schedules in public repositories after 60 days without
activity; the documentation must say how to turn it on again.

## R11. Identity for the automatic change

**Decision** (chosen by the owner, 2026-12-13): A small GitHub App owned by the owner, installed only on this repository, with write access to contents and pull requests.
Its private key is a secret of the GitHub environment `yt-dlp-update`, which only `main` may use.

**Rationale**: GitHub's built-in token does not work for this: pull requests it opens wait for manual approval, its merges start no
publish run, and checks from manually started runs do not satisfy a required check. App tokens last an hour and the key does not expire.

**Alternatives**: A personal access token: works, but acts as the owner and has to be renewed. Letting the built-in token bypass branch
protection: every workflow would gain that right.

## R12. Notification

**Decision**: Rely on GitHub's own email for failed runs. The owner confirmed on 2026-12-13 that they receive these. For scheduled runs it
goes to the person who last changed the schedule; automatic updates never touch that file, so this stays the owner.

**Alternatives**: Opening an issue on failure: more code and one more permission for the same message.

## R13. Testing the pipeline

**Decision**: Four layers:

- unit tests for the Python scripts, with Git, Docker and GitHub replaced by fakes;
- `WorkflowTests.cs`, which reads the workflow files and checks the rules of R2, R7 and R9 (triggers, permissions, pinned actions, what
  publishing depends on);
- `actionlint`, pinned, as part of *Formatting*;
- recorded real runs for what only GitHub can show, listed in [quickstart.md](./quickstart.md).

## R14. Names in stacks and documentation

**Decision** (confirmed by the owner, 2026-12-13): The stacks and the documentation use the real public image name, `ghcr.io/j-c/winnow`. Workflows take the name from the
repository, so a fork publishes to its own. Everything that belongs to a deployment keeps its placeholder.

**Rationale**: A reader cannot deploy from a placeholder (SC-006). The name identifies the project, not an environment, and is public as
soon as the repository is.

## R15. Pinned tools

Looked up on 2026-12-13. Workflows and scripts use the hash or digest; the version is a comment beside it.

| Tool | Version | Hash or digest |
|---|---|---|
| `actions/checkout` | v7.0.1 | `3d3c42e5aac5ba805825da76410c181273ba90b1` |
| `actions/setup-dotnet` | v6.1.0 | `0f4a354dd5547a28c70b7853dbd95d5b67886e73` |
| `actions/upload-artifact` | v7.0.2 | `cf430e030ddbb5b0abf93d22962f4752f3646cd9` |
| `actions/download-artifact` | v8.0.2 | `9000827ccba6bdab643e8b6fd33ac0654aef8333` |
| `actions/create-github-app-token` | v3.4.0 | `f418cff399f7aef4c2f0ad47e25ca7a6abbdd6fc` |
| `ghcr.io/gitleaks/gitleaks` | v8.30.1 | `sha256:c00b6bd0aeb3071cbcb79009cb16a60dd9e0a7c60e2be9ab65d25e6bc8abbb7f` |
| `rhysd/actionlint` | 1.7.12 | `sha256:b1934ee5f1c509618f2508e6eb47ee0d3520686341fec936f3b79331f9315667` |

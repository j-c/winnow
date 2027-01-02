# Contract: workflows and scripts

## Workflows

| File | Starts on | Jobs | Write permission |
|---|---|---|---|
| `checks.yml` | pull request; called by `publish.yml` | Formatting, Build and tests, Browser tests (one job for each engine), Secret scan, Container image, All checks passed | none |
| `publish.yml` | push to `main`; Git tag `v*` | Validate, Checks (calls `checks.yml`), Publish, Version, Moving tags, Published | `packages` in Publish, Version and Moving tags only |
| `yt-dlp-update.yml` | twice a day; by hand, with the input `skip-wait` | Update | through the GitHub App only |

- *Validate* refuses a tag that is not a valid version or whose commit is not on `main`, before any other work.
- *Validate* also looks whether the commit of a version tag has an image already. If so, *Version* publishes it with the version, and *Checks* and
  *Publish* are skipped. *Version* gets no image, so it cannot publish an unchecked one. If the registry does not answer, everything runs.
- *All checks passed* and *Published* are the names that branch protection and the updater rely on. Renaming one breaks them.
- *Moving tags* runs after *Publish* or *Version*, whichever published something, and always looks after both `latest` and `dev`.
- *Published* succeeds when *Validate*, *Checks* and *Publish* succeeded, and *Moving tags* succeeded or was replaced by a newer run. For a
  version tag it also succeeds when *Version* did instead of *Checks* and *Publish*.
- A newer push to a pull request cancels its older run. Runs on `main` and tags are never cancelled.
- Every job has a time limit.

## Scripts

All run from any folder, locally or in CI, and exit with 0 only on success.

| Script | Input | Result |
|---|---|---|
| `scripts/run-tests.sh` (new) | `code` or `browsers` for one part, `quick` for a local check; `WINNOW_TEST_POSTGRES`; `WINNOW_BROWSERS`; Node and browsers installed | Builds the interface, then script tests, all default tests with coverage, tests of the interface, browser tests in three engines, then the report. `quick` runs the same tests side by side, without coverage and with the browser tests in Chromium only; CI does not use it. Fails as the report does. |
| `scripts/coverage.sh` (changed) | `COVERAGE_FLOOR` | As today, plus TRX files; runs every project except the browser tests, even after a failure |
| `scripts/lint.sh` (new) | none | C# formatting, types and formatting of the interface, actionlint on the workflows, shellcheck on the scripts |
| `scripts/build-ui.sh` (spec 004) | `--install` for only the packages | Builds `ui/` into `src/Winnow.Web/wwwroot/` from the locked packages |
| `scripts/secret-scan.sh` (new) | none | Scans the full history |
| `scripts/build-image.sh` (new) | `IMAGE` | Builds the amd64 image with the labels and the commit of [image.md](./image.md) |
| `scripts/container-smoke-test.sh` (changed) | `IMAGE`, `SKIP_BUILD` | As today, plus platform, commit label and `yt-dlp` label; that Winnow knows its commit, and that a version can be written into the image without changing a file |
| `scripts/ci/test_report.py` (new) | TRX folder, projects, and as they apply coverage summary, floor, engines, Vitest results | Markdown report; fails by the rules in [data-model.md](../data-model.md#test-report) |
| `scripts/ci/publish_image.py` (new) | `validate`, `publish` or `move-tags`, with commit and version | Follows [image.md](./image.md) |
| `scripts/ci/ytdlp_update.py` (new) | repository, App token | Follows the diagram in [data-model.md](../data-model.md#yt-dlp-release-what-the-updater-does) |

## Repository settings (made by the owner)

| Setting | Value | When |
|---|---|---|
| Visibility | public | after review of this feature's pull request, before merging it |
| Rule for `main` | pull request required, no approvals; *All checks passed* required; no force push, no deletion | after going public |
| Rule for `v*` tags | no changes, no deletion | after going public |
| Package visibility | public | after the first publish |
| GitHub App | contents and pull requests: write; installed on this repository only | before the first automatic update |
| Environment `yt-dlp-update` | only `main`; variable `UPDATER_CLIENT_ID`, secret `UPDATER_APP_PRIVATE_KEY` | after going public (GitHub Free has environments only in public repositories) |

Until the App exists, the update run fails with a message that says what is missing. Checks and publishing do not depend on it.

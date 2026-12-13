# Quickstart: validating the pipeline

Results are recorded in `checklists/validation.md` with links to the runs. References: [image](./contracts/image.md),
[workflows and settings](./contracts/workflows.md).

## 1. Locally

Needs the .NET SDK, Docker, Python 3 and Playwright's Chromium.

```bash
docker run -d --rm --name winnow-pg -e POSTGRES_PASSWORD=pw -e POSTGRES_DB=winnow_test -p 55432:5432 postgres:17-alpine
export WINNOW_TEST_POSTGRES="Host=localhost;Port=55432;Database=winnow_test;Username=postgres;Password=pw"
scripts/run-tests.sh
dotnet format Winnow.sln --verify-no-changes
scripts/secret-scan.sh
scripts/container-smoke-test.sh
```

All succeed. Without `WINNOW_TEST_POSTGRES`, or without Chromium, `run-tests.sh` must fail and name the skipped tests.

Publishing can be tried against a throwaway registry (`docker run -d -p 5001:5000 registry:2`): publish a commit twice, give it a
version, try the version for another commit, and finish two commits in the wrong order. Expect one digest per commit, a refusal, and
`latest` on the newer commit.

## 2. On pull requests (User Story 1)

This feature's own pull request is the good case. For the bad cases use one throwaway pull request, never merged.
Push one mistake at a time, each replacing the one before, and let its run finish:

| Break | Failing check |
|---|---|
| a compile error | Build and tests |
| a failing assertion | Build and tests; the report shows the test and its error |
| untested code, until coverage is below 90% | Build and tests; the report shows the coverage |
| the PostgreSQL service removed | Build and tests; the report lists the skipped tests |
| wrong indentation | Formatting |
| a made-up key that gitleaks recognises, added and removed again in a second commit | Secret scan |
| a wrong `ENTRYPOINT` | Container image |

In every case *All checks passed* fails and no package version appears. Note how long the good run takes (SC-001: 15 minutes).

Two refused tags, also before the merge, because the rule for `v*` tags later forbids deleting them: `vfoo`, and `v0.0.1` on a commit of the
feature branch. Both runs fail in *Validate* and publish nothing. Delete both tags afterwards.

## 3. Publishing (User Stories 2 and 3)

1. Make the repository public, then merge. The image appears under `sha-<commit>` and `latest` within 20 minutes (SC-002).
2. Make the package public. On a machine without a registry login, pull it and read its commit.
3. Deploy with `deploy/stack.yml`, following only `docs/deployment.md`. It reports healthy (SC-006).
4. After the `yt-dlp` update of §4 has published a second image, update to it, then roll back with the documented command. Time the
   rollback (SC-005: 5 minutes).
5. Tag `v0.1.0`. `0.1.0` has the same digest as the commit's `sha-` tag.

## 4. `yt-dlp` updates (User Story 4)

The Dockerfile holds an older release, so the first run is a real update.

1. Start the update by hand. A pull request appears, passes, merges itself, and the new image's label shows the new version.
2. The next scheduled run reports "nothing to do".
3. Optional: revert the merge. After that is published, start the update again: the release is skipped as undone. Unit tests cover this, so
   it can wait until a release really has to be undone.

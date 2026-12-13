# Validation record: 002-ci-container-images

What was checked, how, and what was not. Steps refer to [quickstart.md](../quickstart.md).

## Local (§1), 2026-12-13

| Check | Result |
|---|---|
| `scripts/run-tests.sh`, everything present | Passed in 2 min 46 s on 2 cores: 819 tests passed, 1 allowed skip, line coverage 100% |
| Without `WINNOW_TEST_POSTGRES` | Failed, and named the 25 skipped tests |
| Without Chromium | Failed, and named the 16 skipped tests |
| With a temporary failing test | Failed; the report showed its error, and the results of every project |
| `scripts/lint.sh` | Passed |
| `scripts/secret-scan.sh` | No leaks |
| `scripts/container-smoke-test.sh` | 13 of 13. The three new checks (platform, commit label, `yt-dlp` label) failed for an image without labels, as intended |

**Found while checking**: without PostgreSQL the report did not say "No PostgreSQL test passed", because a test elsewhere has "Postgres" in
its name. The run failed anyway, because of the skips. Fixed, with a test.

## Publishing against a local registry (§1), 2026-12-13

| Check | Result |
|---|---|
| Newer commit published first, older one last | `latest` stays on the newer commit |
| The same commit again, from another build | The first image is kept |
| A version for a published commit | Same digest as its `sha-` tag; repeating it changes nothing |
| The same version for another commit | Refused; nothing changed |
| Registry not reachable | The run stops; not taken for "not published yet" |

**Found while checking**: adding a version gave the image a new digest, because buildx wrapped it in an index. Fixed, and the script now compares
digests after adding a tag.

## Documentation, on a throwaway single-node Swarm, 2026-12-13

Followed `docs/deployment.md` with `deploy/stack.yml` and two local images in place of the published ones: deployed (healthy in 7 s), backed up,
updated (10 s), rolled back with `docker service rollback` (15 s), restored the backup, deployed the older image again. Both stacks pass
`docker stack config`. Pulling from GitHub's registry is part of §3.

## Acceptance scenarios

"Real run" refers to the quickstart section; results are added below as they happen.

| Scenario | Automated | Real run |
|---|---|---|
| US1-1 a good change passes, nothing published | `WorkflowTests` (no write permission, no publishing on pull requests) | §2 |
| US1-2 each broken rule is named | `test_test_report.py` for tests and coverage | §2 |
| US1-3 database or browser tests cannot run | `test_missing_postgres...`, `test_missing_browser...` | local, and §2 |
| US1-4 the result is for the newest commit | `Only_an_older_run_of_a_pull_request_is_cancelled` | §2 |
| US1-5 the test report | `test_test_report.py` | §2 |
| US2-1 a merge publishes the tested image | `test_publish_image.py`, `Nothing_is_published_before...` | §3 |
| US2-2 a failed check publishes nothing | `Nothing_is_published_before...`, `Published_tells...` | §2 for the checks |
| US2-3 the stack deploys it | `Stacks_and_documentation_name_the_published_image` | local Swarm, and §3 |
| US3-1 an image names its commit | `container-smoke-test.sh` | §3 |
| US3-2 a pinned image stays the same | `test_publishing_a_commit_again_keeps...` | local registry |
| US3-3 rollback | none (needs a Swarm) | local Swarm, and §3 |
| US3-4 a version tag | `VersionTests`, `ValidateTests` | local registry, and §3 |
| US3-5 a version is never replaced | `test_a_version_of_another_commit_is_refused...` | local registry |
| US4-1 a newer release is adopted | `test_a_newer_release_is_proposed_merged_and_published` | §4 |
| US4-2 failed checks | `test_failed_checks_leave_the_proposal_open...` | none |
| US4-3 nothing newer | `test_the_same_or_an_older_release...` | §4 |
| US4-4 undone | `test_a_release_the_owner_has_undone...` | §4, optional |
| US4-5 declined | `test_a_release_declined_by_closing...` | none |
| US5-1 deploy, update, pin and roll back from the documentation | none (needs a Swarm) | local Swarm, and §3 |
| US5-2 pull without a login | none (needs the public package) | §3 |

## On GitHub, before the merge (§2), 2026-12-13

**Good run**: pull request #3, [run 49109002939](https://github.com/j-c/winnow/actions/runs/49109002939). All checks passed in about 4 minutes
(SC-001: 15). *Build and tests* took 3 min 38 s, *Formatting* 1 min 21 s, *Container image* 56 s, *Secret scan* 11 s.

**Deliberate mistakes**, one pull request each, closed afterwards. *All checks passed* failed in all seven, and none of them started a
publishing run (SC-003).

| Mistake | Failed check | Reason shown on the run | Run |
|---|---|---|---|
| compile error (#4) | Build and tests, Container image | the compiler error, in the log | [49109433586](https://github.com/j-c/winnow/actions/runs/49109433586) |
| failing test (#5) | Build and tests | "1 test failed" | [49109439165](https://github.com/j-c/winnow/actions/runs/49109439165) |
| untested code (#6) | Build and tests | "Line coverage 84.2% is below the floor of 90%" | [49109443902](https://github.com/j-c/winnow/actions/runs/49109443902) |
| no PostgreSQL (#7) | Build and tests | "No PostgreSQL test passed", "25 tests were skipped for a reason that is not allowed" | [49109450268](https://github.com/j-c/winnow/actions/runs/49109450268) |
| wrong indentation (#8) | Formatting | the file and line, in the log | [49109453947](https://github.com/j-c/winnow/actions/runs/49109453947) |
| made-up key, removed again in the next commit (#9) | Secret scan | the finding, redacted, in the log | [49109459313](https://github.com/j-c/winnow/actions/runs/49109459313) |
| wrong entry point (#10) | Container image | the failed smoke checks, in the log | [49109464774](https://github.com/j-c/winnow/actions/runs/49109464774) |

**Refused tags**, deleted afterwards: `vfoo` ("not a version") and `v0.0.1` on a commit outside `main` ("not on main"). Both failed in *Validate*;
no later job ran except *Published*, which reported the failure.

**First publish**: signed in with the workflow's token, GitHub's registry answers "not found" for a package that does not exist yet, which the
script takes as "publish it". Tried read-only from #4.

**Found and fixed**: gitleaks reports success when Git fails and no commit was read. `scripts/secret-scan.sh` now fails in that case, with tests.
The GitHub runs were not affected.

**Not seen by the author**: how the report looks on the summary page. Its text was checked locally, its reasons on the runs.

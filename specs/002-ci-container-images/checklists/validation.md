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

## `latest` and `dev` against a local registry (§1), 2027-01-01

| Check | Result |
|---|---|
| The first merge, without any version | `dev` is that commit; there is no `latest`, and the run succeeds |
| A version | `latest` has the same digest as the version; `dev` stays |
| A merge after it | `dev` moves to the new commit; `latest` stays |
| A newer version is tagged, but its image is not there yet | `latest` stays on the version before, and moves once the image is there |
| `v0.10.0` after `v0.9.0` | `latest` moves to `v0.10.0` |
| A pre-release on a newer commit | `latest` stays |
| A run of an old commit that finishes last | Nothing moves |
| Registry not reachable | The run stops |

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
| US4-6 a release waits until it is 3 days old (T048) | `test_a_release_younger_than_three_days_waits`, `test_the_owner_can_skip_the_wait`, `Only_a_run_started_by_hand_can_skip...` | none |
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

## On GitHub, after the merge (§3 and §4), 2026-12-13

The pull request was merged before the repository was public. This did no harm: the first image was published from the private repository, and
the settings followed.

| Check | Result |
|---|---|
| First publish ([run 49111530272](https://github.com/j-c/winnow/actions/runs/49111530272)) | 6 minutes from the merge to the end of the run (SC-002: 20). `latest` and `sha-d4455011...` have the same digest. |
| Settings | Read back from GitHub: rules for `main` (with *All checks passed*) and `v*` tags active without bypass; the environment `yt-dlp-update` is limited to `main`. The required check was missing at first and was added. |
| Pull without a login | Works, after the package was made public separately. |
| Commit of an image (SC-004) | Read from the label with the documented command; it matches the tag, for both images. |
| Published images | Both pass `scripts/container-smoke-test.sh` after being pulled. |
| First automatic update ([run 49114345883](https://github.com/j-c/winnow/actions/runs/49114345883), started by hand) | Pull request #11 changed one line, 2026.10.26 to 2026.12.12. It passed the checks, merged itself and was published in 8 min 30 s, with no action by the owner. `latest` moved to the new image; the earlier one kept its digest. |
| The new `yt-dlp` with YouTube | `yt-dlp` in the published image downloaded the captions of one public video. Not part of the checks. |

**SC-007** (25 hours; since 2026-12-16, 25 hours after the release is 3 days old): the update itself takes minutes and the schedule starts
it every 12 hours. Not timed from a real release.

## On the owner's Swarm, and the first version, 2026-12-14

| Check | Result |
|---|---|
| Deploy a published image (T044, SC-006) | `sha-882abba8...` runs on the owner's Swarm behind a reverse proxy, with nothing built, and made a gist of a real video. The owner found the documentation sufficient. They also had a stack file written by an assistant from that documentation, and the commands written out for PowerShell, so this was not a test of the documentation alone. |
| Update and roll back (T045, SC-005) | Updated to `sha-0d5765f1...`; `docker service rollback` took 25.7 s (limit: 5 minutes). The newest image was deployed again afterwards. Only documentation differed between the two images, so going back over a database change was not tried. |
| First version, `v0.1.0` (T046, [run 49244398043](https://github.com/j-c/winnow/actions/runs/49244398043)) | Published in 4 minutes. `0.1.0` and the commit's tag `sha-0d5765f1...` have the same digest. |
| A scheduled run that finds nothing to do ([run 49232432111](https://github.com/j-c/winnow/actions/runs/49232432111)) | "Nothing to do: main has yt-dlp 2026.12.12, the newest release is 2026.12.12." |

**The schedule is not punctual.** In the first day, GitHub started no run for 17:23 UTC and started the one due at 05:23 UTC at 07:06, 1 h 43 min
late. SC-007 allows 25 hours, so one missed run still fits, but two in a row may not.

## The 3-day wait (T048), 2026-12-16

| Check | Result |
|---|---|
| Unit tests of the updater | 29 passed, 8 of them new: a release less than 3 days old waits and the run says until when; it is adopted once 3 days old; a newer release during the wait starts its own; only `SKIP_WAIT=true` skips the wait, and the pull request and the run say so; a declined release is reported as declined; a release without a valid publication time stops the run |
| Workflow tests | The input `skip-wait` is a boolean that defaults to `false`, its description names the same number of days as the script, and it reaches only the update step |
| Everything else | `scripts/ci` tests: 70 passed. .NET: 848 tests, 820 passed, 28 skipped here (PostgreSQL and browser; CI runs them). `scripts/lint.sh` passed; `scripts/secret-scan.sh` found no leaks |

## Not validated

| Item | Why |
|---|---|
| SC-007, 25 hours from the end of a `yt-dlp` release's 3-day wait to its image | Needs a new release while the schedule runs. |
| A run on GitHub that waits, and one that skips the wait | Needs a release less than 3 days old. Covered by unit tests. |
| Undoing and declining a `yt-dlp` release on GitHub | Optional. Covered by unit tests. |

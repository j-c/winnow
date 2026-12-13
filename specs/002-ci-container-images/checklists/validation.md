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

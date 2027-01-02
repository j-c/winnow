# Data Model: Continuous Integration and Published Container Images

The app's database does not change. These are the records the pipeline keeps in GitHub and the registry.

## Published image

| Field | Where | Rule |
|---|---|---|
| Digest | registry | Identifies the image; equal to the digest that passed the smoke test. With a version it is another one, for the same files |
| Source commit | label `org.opencontainers.image.revision` and tag `sha-<commit>` | 40 hexadecimal characters, a commit on `main` |
| `yt-dlp` version | label `io.github.yt-dlp.version` | Equal to `YTDLP_VERSION` and to what `yt-dlp --version` prints |
| Platform | image | `linux/amd64` only |

One commit has at most one published image, and one more for each of its versions, which differs only in the version written into it.

## Reference

| Kind | Example | May move |
|---|---|---|
| Commit | `sha-` + 40 characters | never |
| Version | `v1.2.3`, `v1.0.0-rc.1` | never |
| Newest version | `latest` | only forward, to the highest version that has an image; a pre-release does not count |
| Newest build | `dev` | only forward, to the newest commit on `main` that has an image |

## Test report

| Field | Rule |
|---|---|
| Totals | passed, failed, skipped, per project and overall |
| Failed test | full name and error, shortened when long |
| Skipped test | full name, reason, and whether the reason is allowed |
| Line coverage | percentage and floor, or "not measured" |
| Result | fail if a test failed, a skip is not allowed, a project, an engine or a required group is missing, or coverage is missing or below the floor. In CI each part has its own report: the code, and the browser tests of each engine |

## `yt-dlp` release: what the updater does

```text
newest release
 ├─ name, files or date not as expected .. stop, run fails
 ├─ not newer than the one on main ....... nothing to do
 ├─ main held it before .................. skipped (undone by the owner)
 ├─ its pull request was closed .......... skipped (declined by the owner)
 ├─ less than 3 days old ................. waiting, unless the owner skips the wait in a run started by hand
 └─ otherwise ............................ proposed
      ├─ checks fail or time out ......... stays open, run fails, next run tries again
      └─ checks pass ..................... merged
           ├─ published .................. done
           └─ publishing failed .......... run fails
```

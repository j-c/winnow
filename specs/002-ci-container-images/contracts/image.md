# Contract: published image

What a deployer can rely on. The registry is `ghcr.io/<owner>/<repository>`, in lower case.

| Event | Tags |
|---|---|
| Merge to `main`, all checks passed | `sha-<commit>` is added; `latest` moves forward |
| Git tag `v<version>` on a commit of `main`, all checks passed for that commit | `v<version>` is added to that commit's image |
| Pull request, failed check, any other Git tag | none |

- `<version>` is a semantic version, optionally with a pre-release part. Versions with build metadata (`+`) are refused, because image
  tags cannot contain it.
- An image is published only after all checks passed, so a version of a commit that has one does not run them again (since 2026-12-28).
- The image tag is the same as the Git tag, with the `v` (changed 2026-12-24). `0.1.0` and `0.2.1` were published without it and stay.
- There are no moving tags other than `latest` (no `1` or `1.2`).
- `sha-` and version tags never change. Pin one of them, or the digest (`@sha256:...`), which the registry itself guarantees.
- Nothing is deleted automatically.

What is inside: Winnow with its web interface as plain files (since spec 004), and `yt-dlp`. Node and npm are used only while the image is
built and are not in it.

Labels: `org.opencontainers.image.revision` (commit), `.source` (repository), `.created` (build time), `.version` (the commit, because the
image exists before it gets a version), and `io.github.yt-dlp.version`.

Find the commit of an image:

```bash
docker buildx imagetools inspect ghcr.io/<owner>/<repository>:latest --format '{{json .Image.Config.Labels}}'
```

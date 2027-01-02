# Contract: published image

What a deployer can rely on. The registry is `ghcr.io/<owner>/<repository>`, in lower case.

| Event | Tags |
|---|---|
| Merge to `main`, all checks passed | `sha-<commit>` is added; `dev` moves forward |
| Git tag `v<version>` on a commit of `main`, all checks passed for that commit | that commit's image is published as `v<version>`, with the version written into it; `latest` moves forward |
| Pull request, failed check, any other Git tag | none |

- `<version>` is a semantic version, optionally with a pre-release part. Versions with build metadata (`+`) are refused, because image
  tags cannot contain it.
- An image is published only after all checks passed, so a version of a commit that has one does not run them again (since 2026-12-28).
- The image tag is the same as the Git tag, with the `v` (changed 2026-12-24). `0.1.0` and `0.2.1` were published without it and stay.
- An image with a version has the same files as its `sha-<commit>`, layer by layer, and the same settings, plus `WINNOW_VERSION`. So its digest is
  another one (since 2026-12-31; until `v0.8.1` it was the same image with a second tag).
- `latest` is the image of the highest version, with the same digest. A pre-release such as `v1.2.3-rc.1` never becomes `latest`.
- `dev` is the image of the newest commit on `main` that has one, with the same digest. Until 2027-01-02 `latest` was that image.
- There are no other moving tags (no `1` or `1.2`).
- `sha-` and version tags never change. Pin one of them, or the digest (`@sha256:...`), which the registry itself guarantees.
- Nothing is deleted automatically.

What is inside: Winnow with its web interface as plain files (since spec 004), and `yt-dlp`. Node and npm are used only while the image is
built and are not in it.

Labels: `org.opencontainers.image.revision` (commit), `.source` (repository), `.created` (build time), `.version` (the version, or the commit for
an image without one), and `io.github.yt-dlp.version`.

Winnow reads `WINNOW_VERSION` and `WINNOW_COMMIT` from its environment and shows one of them at the end of its settings. The image sets them; they
are not meant to be set by a deployer.

Find the commit of an image:

```bash
docker buildx imagetools inspect ghcr.io/<owner>/<repository>:latest --format '{{json .Image.Config.Labels}}'
```

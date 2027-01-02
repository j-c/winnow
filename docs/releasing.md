# Releasing

For the maintainer: what happens by itself, how to make a version, and the GitHub settings it all depends on. Deployers want
[deployment](./deployment.md).

## What happens by itself

| When | What |
|---|---|
| A pull request is opened or updated | Every check runs. Nothing is published. The test report is on the run's summary page. |
| A pull request is merged | The same checks run on `main`. If they pass, the image is published as `sha-<commit>` and `dev`. |
| Once a month | Newer npm packages of the web interface, once they are 7 days old, get a pull request each. You merge them. |
| Twice a day | A newer `yt-dlp` release, once it is 3 days old, gets a pull request that merges and publishes itself, as `dev`. |

The checks are scripts you can run yourself: see "Tests" in the [README](../README.md#tests).

## Making a version

```bash
git checkout main && git pull
git tag v1.2.3 && git push origin v1.2.3
```

The commit's image is also published as `v1.2.3`, the same name as in Git, with the version written into it, so that Winnow shows it at the end of
its settings. Nothing is built or tested again: its files are those that passed every check, which is made sure of. So this takes about a minute. If the commit has no image yet, for example right after a merge, the checks run first.

`latest` then moves to it, if it is the highest version. A version such as `v1.2.3-rc.1` never becomes `latest`.

Versions look like `v1.2.3` or `v1.2.3-rc.1` and must be on `main`; anything else is refused and publishes nothing. A published version cannot be
moved to another commit: make a new one.

## The browser button

The button for Edge and Chrome (`ui/extension/`) is in the image, and people download it from the settings of their own Winnow. It is in no store. When
one of its files changes, raise `version` in `ui/extension/manifest.json` in the same pull request: the page for extensions shows it, and it is the only
way to see which one a browser has. It has numbers of its own, because most versions of Winnow do not change it.

`key` in that file is the public half of a key whose private half was not kept. It gives the button the same identity in every folder, so that an
update keeps the address of Winnow. Never change it. A store would sign the button with a key of its own.

## `yt-dlp` updates

The checks use recorded captions, so they do not show whether YouTube accepts a new release. Try one video after you deploy it.

An update is in `dev` at once, but in `latest` only when you make the next version. When YouTube no longer works with the `yt-dlp` of the newest
version, make a version for the update alone.

A release is adopted only once it is 3 days old. A release taken over by an attacker is usually found and withdrawn within hours or days,
and a withdrawn release is never adopted. Until then, each run says when the release will be adopted. If a newer release comes out during
the wait, the newer one is adopted once it is 3 days old. The wait lowers the risk but does not remove it: `yt-dlp` runs inside the Winnow
container, with access to its secrets and data.

- **Undo a release**: open its pull request, press *Revert* and merge the revert. The image with the earlier `yt-dlp` becomes `dev`, and the
  same release is not adopted again. A later one is. If a version has the bad release, make a new version after the revert.
- **Decline a release** whose checks fail: close its pull request. Otherwise it is tried again twice a day, with an email each time.
- **Update now**: *Actions → yt-dlp update → Run workflow*. Tick *Skip the wait* to adopt a release that is less than 3 days old, for
  example when YouTube no longer works with the one you have. Its pull request says that the wait was skipped.
- **Paused schedule**: GitHub pauses schedules in public repositories after 60 days without activity. Turn it on again under *Actions → yt-dlp
  update*.

## Packages of the web interface

They come from npm, where a harmful version is usually found within hours or days. So everything waits, and nothing is installed that is not in the
lock file:

- **Version updates** come from Dependabot once a month, and only for versions that are at least 7 days old. Merge them when the checks pass.
- **Security updates** from Dependabot come at once. If npm refuses such a version because it is younger than 7 days, add
  `min-release-age-exclude=<package>` to `ui/.npmrc` in that pull request, and remove it when the version is old enough.
- **By hand**: change the version in `ui/package.json`, run `npm install` in `ui/`, and commit both files. Needs npm 11.10 or newer, because older
  ones ignore the wait without a word; `scripts/build-ui.sh` checks that.

No package runs code while it is installed (`ignore-scripts`), and only three of them end up in the page that the browser loads.

## When a run fails

GitHub emails you. Open the run and read its summary first. If the cause was outside (a download, the registry), use *Re-run failed jobs*. After a
day use *Re-run all jobs* instead, because the built image is kept between jobs for one day only. Running again never replaces a
published image.

## GitHub settings

Do these once, in this order, when the repository becomes public.

1. **Visibility**: *Settings → General → Danger Zone → Change visibility → Public*. Everything in the history becomes readable, so run
   `scripts/secret-scan.sh` first.
2. **Rule for `main`**: *Settings → Rules → Rulesets → New branch ruleset*. Enforcement *Active*, target *Include default branch*, no
   bypass. Turn on *Restrict deletions*, *Block force pushes*, *Require a pull request before merging* with 0 approvals, and *Require status
   checks to pass* with **All checks passed**.
3. **Rule for versions**: *New tag ruleset*. Enforcement *Active*, target the pattern `v*`. Turn on *Restrict updates* and *Restrict
   deletions*.
4. **Updater**: the next section.
5. **Package**: after the first publish, open the package `winnow` from your profile, then *Package settings → Change visibility → Public*.

### The updater's GitHub App

GitHub's built-in token cannot do this job: its pull requests wait for approval, and its merges do not start a publish.

**Create the App** (*your Settings → Developer settings → GitHub Apps → New GitHub App*):

1. A unique name, the repository as homepage, *Webhook → Active* off. Leave the callback, setup and device-flow fields empty.
2. Repository permissions: *Contents* and *Pull requests*, both *Read and write*. Nothing else.
3. *Only on this account*, then create it and note its **Client ID**.
4. *Install App* → your account → *Only select repositories* → this repository.

**Store its key** (needs a public repository on GitHub Free):

1. *Repository Settings → Environments → New environment*, named `yt-dlp-update`.
2. *Deployment branches and tags → Selected branches and tags → Add rule*: `main`.
3. Environment variable `UPDATER_CLIENT_ID`: the Client ID.
4. On the App's page, *Generate a private key*. Put the whole content of the downloaded file in the environment secret
   `UPDATER_APP_PRIVATE_KEY`, then delete the file.

Never put the key in the repository. If it may have leaked, delete it on the App's page and make a new one; that is enough to disable it.

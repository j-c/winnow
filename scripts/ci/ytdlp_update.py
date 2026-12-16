#!/usr/bin/env python3
"""Adopts a newer yt-dlp release without the owner: one pull request that changes one line, merged when every check has passed.

Waits until the release is 3 days old, so that a release taken over by an attacker is likely to be found and withdrawn first; the owner
can skip the wait in a run started by hand (SKIP_WAIT=true).
Skips a release that main held before (the owner has undone it) and one whose pull request was closed (the owner has declined it).
Fails, so that GitHub tells the owner, when anything goes wrong, publishing included.
Design: specs/002-ci-container-images/research.md R10.

GH_TOKEN is the updater App's token (writes), READ_TOKEN the workflow's own (reads releases and checks).
"""

import json
import os
import re
import subprocess
import sys
import time
from datetime import datetime, timedelta, timezone
from pathlib import Path
from urllib.parse import quote

# These are names of jobs in checks.yml and publish.yml; WorkflowTests.cs compares them.
CHECK_BEFORE_MERGE = "All checks passed"
CHECK_AFTER_MERGE = "Published"

BRANCH = "automation/yt-dlp"
RELEASES = "repos/yt-dlp/yt-dlp/releases/latest"
NEEDED_FILES = ("yt-dlp_linux", "SHA2-256SUMS")
RELEASE_NAME = re.compile(r"[0-9]{4}(?:\.[0-9]{1,2}){2}(?:\.[0-9]+)?")
VERSION_LINE = re.compile(r"^ARG YTDLP_VERSION=(.*)$", re.MULTILINE)
ADOPT_AFTER = timedelta(days=3)
WAIT_MINUTES = 45
POLL_SECONDS = 20


class Failed(Exception):
    """Something the owner should hear about."""


def run(*command, token=None):
    env = {**os.environ, "GH_TOKEN": token} if token else None
    return subprocess.run(command, capture_output=True, text=True, check=False, env=env)


def output_of(*command, token=None):
    result = run(*command, token=token)
    if result.returncode != 0:
        raise Failed(f"{' '.join(command[:3])} failed: {result.stderr.strip()}")
    return result.stdout.strip()


def now():
    return datetime.now(timezone.utc)


def when(moment):
    return moment.strftime("%Y-%m-%d %H:%M UTC")


def title(version):
    return f"chore: update yt-dlp to {version}"


def parse(version):
    if not RELEASE_NAME.fullmatch(version):
        raise Failed(f"{version!r} does not look like a yt-dlp version")
    return tuple(int(part) for part in version.split("."))


def newest_release():
    release = json.loads(output_of("gh", "api", RELEASES, token=os.environ["READ_TOKEN"]))
    version = release["tag_name"]
    parse(version)
    missing = set(NEEDED_FILES) - {asset["name"] for asset in release["assets"]}
    if missing:
        raise Failed(f"yt-dlp {version} does not have {', '.join(sorted(missing))} yet")
    try:
        published = datetime.fromisoformat(release["published_at"])
    except (KeyError, TypeError, ValueError):
        published = None
    if published is None or published.utcoffset() is None:
        raise Failed(f"yt-dlp {version} has no valid publication time: {release.get('published_at')!r}")
    return version, published


def version_in(dockerfile):
    found = VERSION_LINE.findall(dockerfile)
    if len(found) != 1:
        raise Failed(f"The Dockerfile has {len(found)} 'ARG YTDLP_VERSION=' lines instead of one")
    return found[0]


def was_on_main(version):
    line = f"^ARG YTDLP_VERSION={re.escape(version)}$"
    return bool(output_of("git", "log", "--first-parent", "-m", "--format=%H", "-G", line, "origin/main", "--", "Dockerfile"))


def own_pulls(state):
    """Pull requests from this repository's branch. A stranger's fork can have a branch of the same name: never touch those."""
    fields = "number,title,mergedAt,isCrossRepository"
    pulls = json.loads(output_of("gh", "pr", "list", "--head", BRANCH, "--state", state, "--limit", "200", "--json", fields))
    return [pull for pull in pulls if not pull["isCrossRepository"]]


def require_only_the_version(numstat):
    if numstat != "1\t1\tDockerfile":
        raise Failed(f"The update would change more than the yt-dlp version:\n{numstat}")


def propose(current, version, skipped_wait):
    """One commit on top of the current main, and one open pull request for it. Returns both."""
    output_of("git", "checkout", "-q", "-B", BRANCH, "origin/main")
    dockerfile = Path("Dockerfile")
    dockerfile.write_text(VERSION_LINE.sub(f"ARG YTDLP_VERSION={version}", dockerfile.read_text(encoding="utf-8")), encoding="utf-8")
    bot = f"{os.environ['APP_SLUG']}[bot]"
    output_of("git", "-c", f"user.name={bot}", "-c", f"user.email={bot}@users.noreply.github.com", "commit", "-q", "-a", "-m", title(version))
    require_only_the_version(output_of("git", "diff", "--numstat", "origin/main", "HEAD"))
    commit = output_of("git", "rev-parse", "HEAD")
    # gh hands the App's token to Git, so it is in no command line and no file.
    output_of("git", "-c", "credential.helper=", "-c", "credential.helper=!gh auth git-credential",
              "push", "-q", "--force", "origin", f"HEAD:refs/heads/{BRANCH}")

    body = (f"Updates yt-dlp from {current} to {version} ([release notes](https://github.com/yt-dlp/yt-dlp/releases/tag/{version})).\n\n"
            "Merges itself when every check has passed, and is then published. The checks do not try YouTube itself.\n\n"
            + (f"The owner skipped the wait: this release is less than {ADOPT_AFTER.days} days old.\n\n" if skipped_wait else "") +
            "To decline this release, close this pull request. To undo it later, revert the merge. Either way it is not proposed again.")
    if pulls := own_pulls("open"):
        number = str(pulls[0]["number"])
        output_of("gh", "api", "-X", "PATCH", f"repos/{os.environ['GITHUB_REPOSITORY']}/pulls/{number}", "-f", f"title={title(version)}", "-f", f"body={body}")
    else:
        url = output_of("gh", "pr", "create", "--base", "main", "--head", BRANCH, "--title", title(version), "--body", body)
        number = url.rsplit("/", 1)[-1]
    return commit, number


def wait_for(check, commit):
    path = f"repos/{os.environ['GITHUB_REPOSITORY']}/commits/{commit}/check-runs?check_name={quote(check)}&filter=latest"
    deadline = time.monotonic() + WAIT_MINUTES * 60
    while time.monotonic() < deadline:
        runs = json.loads(output_of("gh", "api", path, token=os.environ["READ_TOKEN"]))["check_runs"]
        if runs and runs[0]["status"] == "completed":
            if runs[0]["conclusion"] != "success":
                raise Failed(f"'{check}' ended as {runs[0]['conclusion']} for {commit}: {runs[0]['html_url']}")
            return
        time.sleep(POLL_SECONDS)
    raise Failed(f"'{check}' did not finish for {commit} within {WAIT_MINUTES} minutes")


def update():
    version, published = newest_release()
    current = version_in(output_of("git", "show", "origin/main:Dockerfile"))
    if parse(version) <= parse(current):
        return f"Nothing to do: main has yt-dlp {current}, the newest release is {version}."
    if was_on_main(version):
        return f"Skipped: yt-dlp {version} was on main before and has been undone. A later release will be adopted."
    if any(pull["title"] == title(version) and not pull["mergedAt"] for pull in own_pulls("closed")):
        return f"Skipped: yt-dlp {version} was declined by closing its pull request. A later release will be adopted."
    ready = published + ADOPT_AFTER
    too_young = now() < ready
    if too_young and os.environ.get("SKIP_WAIT") != "true":
        return (f"Waiting: yt-dlp {version} was published {when(published)} and is adopted from {when(ready)}, once it is "
                f"{ADOPT_AFTER.days} days old. To adopt it now, run this workflow by hand with 'Skip the wait'.")
    skipped_wait = too_young

    commit, number = propose(current, version, skipped_wait)
    print(f"Pull request {number}: yt-dlp {current} to {version}, commit {commit}. Waiting for the checks.", flush=True)
    wait_for(CHECK_BEFORE_MERGE, commit)
    output_of("gh", "pr", "merge", number, "--squash", "--match-head-commit", commit, "--subject", f"{title(version)} (#{number})", "--body", "")
    merged = output_of("gh", "pr", "view", number, "--json", "mergeCommit", "--jq", ".mergeCommit.oid")
    print(f"Merged as {merged}. Waiting for the image.", flush=True)
    wait_for(CHECK_AFTER_MERGE, merged)
    return f"yt-dlp {version} is merged and published as `sha-{merged}`." + (" The owner skipped the wait." if skipped_wait else "")


def report(text):
    print(text)
    if target := os.environ.get("GITHUB_STEP_SUMMARY"):
        with open(target, "a", encoding="utf-8") as summary:
            summary.write(text + "\n")


def main():
    try:
        report(update())
    except Failed as reason:
        report(f"The yt-dlp update failed. {reason}")
        if os.environ.get("GITHUB_ACTIONS"):
            print("::error title=yt-dlp update::" + str(reason).replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A"))
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())

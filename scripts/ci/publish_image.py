#!/usr/bin/env python3
"""Decides under which names an image is published, and publishes it (specs/002-ci-container-images/contracts/image.md).

  validate   may this push publish, under which version, and is there an image already? Writes `commit`, `version` and `has-image`
             for the next jobs
  publish    gives the tested image its commit tag and, for a version tag, publishes it also with its version written into it.
             Without --image it does only that, with the image that the commit has already
  move-tags  points `latest` at the highest version that has an image, and `dev` at the newest commit on main that has one

The image repository comes from IMAGE_REPOSITORY; the commit is the one checked out. Commit and version tags never move.
"""

import argparse
import json
import os
import re
import subprocess
import sys
from dataclasses import dataclass

REVISION_LABEL = "org.opencontainers.image.revision"
MAIN = "origin/main"
VERSION_FOLDER = os.path.join(os.path.dirname(os.path.abspath(__file__)), "version")
# How far back to look for a commit with an image.
RECENT_COMMITS = 50

# Semantic versioning without build metadata: an image tag cannot contain "+".
NUMBER = r"(?:0|[1-9][0-9]*)"
PRE_RELEASE = rf"(?:{NUMBER}|[0-9]*[a-zA-Z-][0-9a-zA-Z-]*)"
VERSION_TAG = re.compile(rf"v{NUMBER}\.{NUMBER}\.{NUMBER}(?:-{PRE_RELEASE}(?:\.{PRE_RELEASE})*)?")
MAX_TAG_LENGTH = 128


class Refused(Exception):
    """The reason not to go on, in words for the log."""


@dataclass
class Image:
    digest: str
    revision: str | None
    layers: list[str]  # checksums of its files, layer by layer


def run(*command):
    return subprocess.run(command, capture_output=True, text=True, check=False)


def output_of(*command):
    result = run(*command)
    if result.returncode != 0:
        raise Refused(f"{' '.join(command)} failed: {result.stderr.strip()}")
    return result.stdout.strip()


def repository():
    return os.environ["IMAGE_REPOSITORY"].lower()


def find_image(reference):
    """The published image, or None when the registry says that there is none. Any other answer stops the run: taking a failed
    lookup for "absent" could replace a published image."""
    command = ("docker", "buildx", "imagetools", "inspect", reference, "--format", "{{json .}}")
    result = run(*command)
    if result.returncode != 0:
        if result.stderr.strip().endswith(f"{reference}: not found"):
            return None
        raise Refused(f"Looking up {reference} failed: {result.stderr.strip()}")
    found = json.loads(result.stdout)
    labels = found["image"]["config"].get("Labels") or {}
    layers = (found["image"].get("rootfs") or {}).get("diff_ids") or []
    return Image(found["manifest"]["digest"], labels.get(REVISION_LABEL), layers)


def point(tag, image):
    """Adds a tag to a published image. Without --prefer-index=false the registry would get a new index around it, with another
    digest."""
    reference = f"{repository()}:{tag}"
    output_of("docker", "buildx", "imagetools", "create", "--prefer-index=false", "-t", reference, f"{repository()}@{image.digest}")
    tagged = find_image(reference)
    if tagged is None or tagged.digest != image.digest:
        raise Refused(f"{reference} gives {tagged.digest if tagged else 'nothing'} instead of {image.digest}")
    print(f"{reference} -> {image.digest} (commit {image.revision})")


def add_version(version, image):
    """Publishes the image also with its version written into it, so that Winnow can show it. Nothing is built: only settings are added.
    That every file is still the one that passed the checks is made sure of before anything is pushed."""
    reference = f"{repository()}:{version}"
    output_of("docker", "buildx", "build", "--load", "--platform", "linux/amd64", "--provenance=false", "--sbom=false",
              "--build-arg", f"IMAGE={repository()}@{image.digest}", "--build-arg", f"VERSION={version}", "-t", reference, VERSION_FOLDER)
    layers = json.loads(output_of("docker", "image", "inspect", "-f", "{{json .RootFS.Layers}}", reference))
    if not image.layers or layers != image.layers:
        raise Refused(f"The image with the version {version} does not have the same files as {image.digest}")
    output_of("docker", "push", reference)
    published = find_image(reference)
    if published is None or (published.revision, published.layers) != (image.revision, image.layers):
        raise Refused(f"{reference} was pushed, but the registry has {published.digest if published else 'nothing'} instead")
    print(f"{reference} -> {published.digest} (the files of {image.digest}, commit {image.revision})")


def has_image(commit):
    """Whether an image of this commit is published, which happens only after every check has passed. If the registry cannot tell, the
    checks just run again."""
    try:
        image = find_image(f"{repository()}:sha-{commit}")
    except Refused as reason:
        print(f"{reason}. So every check runs.")
        return False
    return image is not None and image.revision == commit


def validate():
    commit = output_of("git", "rev-parse", "HEAD")
    name = os.environ["GITHUB_REF_NAME"]
    version = ""
    if os.environ["GITHUB_REF_TYPE"] == "tag":
        if not VERSION_TAG.fullmatch(name) or len(name) > MAX_TAG_LENGTH:
            raise Refused(f"{name!r} is not a version such as v1.2.3 or v1.2.3-rc.1; nothing is published")
        version = name
        if run("git", "merge-base", "--is-ancestor", commit, MAIN).returncode != 0:
            raise Refused(f"{name} is on {commit}, which is not on main; nothing is published")
    elif name != "main":
        raise Refused(f"Only main and version tags publish, not {name!r}")
    tested = version != "" and has_image(commit)
    with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf-8") as output:
        output.write(f"commit={commit}\nversion={version}\nhas-image={str(tested).lower()}\n")
    print(f"Commit {commit}, version {version or '(none)'}, {'has an image that passed every check' if tested else 'every check runs'}")


def publish(local_image, version):
    commit = output_of("git", "rev-parse", "HEAD")
    versioned = find_image(f"{repository()}:{version}") if version else None
    if versioned and versioned.revision != commit:
        raise Refused(f"Version {version} is already published from commit {versioned.revision}; choose a new version")

    reference = f"{repository()}:sha-{commit}"
    image = find_image(reference)
    if image is None and local_image is None:
        raise Refused(f"{reference} is not published, so there is nothing to give a version to")
    if image is None:
        built_from = output_of("docker", "image", "inspect", "-f", f'{{{{index .Config.Labels "{REVISION_LABEL}"}}}}', local_image)
        if built_from != commit:
            raise Refused(f"{local_image} was built from {built_from}, not from {commit}")
        output_of("docker", "tag", local_image, reference)
        output_of("docker", "push", reference)
        image = find_image(reference)
        if image is None:
            raise Refused(f"{reference} was pushed, but the registry does not have it")
        print(f"{reference} -> {image.digest}")
    else:
        print(f"{reference} is already published as {image.digest}; it is kept")
    if image.revision != commit:
        raise Refused(f"{reference} holds an image of commit {image.revision}")

    if version and versioned is None:
        add_version(version, image)


def newest_build():
    commits = output_of("git", "rev-list", "--first-parent", f"--max-count={RECENT_COMMITS}", MAIN).split()
    image = next((found for commit in commits if (found := find_image(f"{repository()}:sha-{commit}"))), None)
    if image is None:
        raise Refused(f"None of the last {len(commits)} commits on main has an image")
    return image


def newest_version():
    """The image of the highest version that has one, or None. A pre-release does not count: who takes `latest` did not ask for it."""
    tags = output_of("git", "tag", "--list", "v*").split()
    versions = [tag for tag in tags if VERSION_TAG.fullmatch(tag) and "-" not in tag]
    versions.sort(key=lambda tag: [int(number) for number in tag[1:].split(".")], reverse=True)
    return next((found for version in versions if (found := find_image(f"{repository()}:{version}"))), None)


def move_tags():
    """Both every time, whatever was just published: of several waiting runs GitHub keeps only the last."""
    for tag, image in (("dev", newest_build()), ("latest", newest_version())):
        if image is None:
            print(f"No version has an image yet, so {tag} is left as it is")
            continue
        current = find_image(f"{repository()}:{tag}")
        if current and current.digest == image.digest:
            print(f"{tag} is already {image.digest} (commit {image.revision})")
        else:
            point(tag, image)


def main(arguments=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("validate")
    publishing = commands.add_parser("publish")
    publishing.add_argument("--image", help="the local image that passed the smoke test; not needed when the commit has a published one")
    publishing.add_argument("--version", default="", help="the version, exactly as its Git tag (v1.2.3); empty for a merge to main")
    commands.add_parser("move-tags")
    options = parser.parse_args(arguments)
    try:
        if options.command == "validate":
            validate()
        elif options.command == "publish":
            publish(options.image, options.version)
        else:
            move_tags()
    except Refused as reason:
        print(f"{'::error title=Publishing::' if os.environ.get('GITHUB_ACTIONS') else ''}{reason}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())

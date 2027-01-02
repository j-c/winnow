"""Tests for publish_image.py. Docker and Git are replaced by a small fake registry and history."""

import contextlib
import io
import json
import os
import subprocess
import tempfile
import unittest
import unittest.mock

import publish_image as pi

REPOSITORY = "ghcr.io/example/winnow"
A, B, C = "a" * 40, "b" * 40, "c" * 40
LOCAL = "winnow:ci"


class FakeTools:
    """Answers the docker and git commands the script uses, and remembers what was changed."""

    def __init__(self, main=(A,), head=A, local_revision=None):
        self.main = list(main)  # oldest first
        self.head = head
        self.versions = []  # the version tags in Git, in any order
        self.local = {"digest": "sha256:local", "revision": local_revision or head, "layers": ["sha256:local-files"]}
        self.tagged = None
        self.versioned = {}  # images with a version, before they are pushed
        self.version_changes_files = False
        self.push_loses_files = False
        self.tags = {}
        self.changes = []
        self.lookup_error = None
        self.create_changes_digest = False

    def add(self, tag, commit, digest=None):
        self.tags[f"{REPOSITORY}:{tag}"] = {"digest": digest or f"sha256:{commit[:8]}", "revision": commit, "layers": [f"sha256:files-of-{commit[:8]}"]}

    def __call__(self, *command):
        match command:
            case ("git", "rev-parse", "HEAD"):
                return self.done(self.head)
            case ("git", "merge-base", "--is-ancestor", commit, "origin/main"):
                return self.done(code=0 if commit in self.main else 1)
            case ("git", "rev-list", "--first-parent", _, "origin/main"):
                return self.done("\n".join(reversed(self.main)))
            case ("git", "tag", "--list", "v*"):
                return self.done("\n".join(self.versions))
            case ("docker", "image", "inspect", "-f", _, image) if image == LOCAL:
                return self.done(self.local["revision"])
            case ("docker", "buildx", "imagetools", "inspect", reference, "--format", "{{json .}}"):
                if self.lookup_error:
                    return self.done(error=self.lookup_error, code=1)
                if reference not in self.tags:
                    return self.done(error=f"ERROR: {reference}: not found", code=1)
                image = self.tags[reference]
                return self.done(json.dumps({
                    "manifest": {"digest": image["digest"]},
                    "image": {"config": {"Labels": {"org.opencontainers.image.revision": image["revision"]}},
                              "rootfs": {"type": "layers", "diff_ids": image["layers"]}}}))
            case ("docker", "tag", image, reference) if image == LOCAL:
                self.tagged = reference
                return self.done()
            case ("docker", "push", reference) if reference == self.tagged:
                self.tags[reference] = dict(self.local)
                self.changes.append(("push", reference))
                return self.done()
            case ("docker", "buildx", "build", "--load", "--platform", "linux/amd64", "--provenance=false", "--sbom=false",
                  "--build-arg", source, "--build-arg", version, "-t", reference, folder):
                assert os.path.isfile(os.path.join(folder, "Dockerfile")) and reference.endswith(":" + version.removeprefix("VERSION="))
                digest = source.removeprefix(f"IMAGE={REPOSITORY}@")
                base = next(i for i in self.tags.values() if i["digest"] == digest)
                self.versioned[reference] = {**base, "digest": "sha256:with-version"}
                if self.version_changes_files:
                    self.versioned[reference]["layers"] = [*base["layers"], "sha256:more"]
                return self.done()
            case ("docker", "image", "inspect", "-f", "{{json .RootFS.Layers}}", reference):
                return self.done(json.dumps(self.versioned[reference]["layers"]))
            case ("docker", "push", reference) if reference in self.versioned:
                self.tags[reference] = {**self.versioned[reference], **({"layers": []} if self.push_loses_files else {})}
                self.changes.append(("push", reference))
                return self.done()
            case ("docker", "buildx", "imagetools", "create", "--prefer-index=false", "-t", target, source):
                digest = source.removeprefix(REPOSITORY + "@")
                self.tags[target] = next(dict(i) for i in self.tags.values() if i["digest"] == digest)
                if self.create_changes_digest:
                    self.tags[target]["digest"] = "sha256:wrapped"
                self.changes.append(("create", target))
                return self.done()
        raise AssertionError(f"Unexpected command {command}")

    @staticmethod
    def done(output="", error="", code=0):
        return subprocess.CompletedProcess([], code, output, error)


class PublishTestCase(unittest.TestCase):
    def run_command(self, tools, *arguments, **env):
        out = io.StringIO()
        env = {"IMAGE_REPOSITORY": "ghcr.io/Example/Winnow", **env}
        with (unittest.mock.patch.object(pi, "run", tools), unittest.mock.patch.dict(os.environ, env, clear=True),
              contextlib.redirect_stdout(out), contextlib.redirect_stderr(out)):
            return pi.main(list(arguments)), out.getvalue()

    def add_version(self, tools, version="v1.2.3"):
        return self.run_command(tools, "publish", "--version", version)

    def publish(self, tools, version=""):
        return self.run_command(tools, "publish", "--image", LOCAL, "--version", version)


class PublishTests(PublishTestCase):
    def test_a_new_commit_is_pushed_under_its_commit_in_lower_case(self):
        tools = FakeTools()
        code, out = self.publish(tools)
        self.assertEqual(0, code, out)
        self.assertEqual([("push", f"{REPOSITORY}:sha-{A}")], tools.changes)
        self.assertIn("sha256:local", out)

    def test_publishing_a_commit_again_keeps_the_first_image(self):
        tools = FakeTools()
        tools.add(f"sha-{A}", A, "sha256:first")
        code, _ = self.publish(tools)
        self.assertEqual(0, code)
        self.assertEqual([], tools.changes)

    def test_only_an_explicit_not_found_counts_as_absent(self):
        for error in ("ERROR: failed to do request: connection refused", "ERROR: denied: permission_denied",
                      "ERROR: unexpected status 500", "ERROR: host not found"):
            with self.subTest(error):
                tools = FakeTools()
                tools.lookup_error = error
                code, out = self.publish(tools)
                self.assertEqual(1, code)
                self.assertIn(error, out)
                self.assertEqual([], tools.changes)

    def test_an_image_built_from_another_commit_is_refused(self):
        tools = FakeTools(local_revision=B)
        code, out = self.publish(tools)
        self.assertEqual(1, code)
        self.assertIn("built from", out)
        self.assertEqual([], tools.changes)

    def test_a_commit_tag_that_holds_another_commit_is_refused(self):
        tools = FakeTools()
        tools.add(f"sha-{A}", B)
        self.assertEqual(1, self.publish(tools)[0])
        self.assertEqual([], tools.changes)

    def test_a_failed_push_fails(self):
        tools = FakeTools()
        original = tools.__call__
        failing = lambda *c: tools.done(error="no space", code=1) if c[:2] == ("docker", "push") else original(*c)
        code, out = self.publish(failing)
        self.assertEqual(1, code)
        self.assertIn("no space", out)


class VersionTests(PublishTestCase):
    def assert_has_the_files_of_its_commit(self, tools):
        commit, version = tools.tags[f"{REPOSITORY}:sha-{A}"], tools.tags[f"{REPOSITORY}:v1.2.3"]
        self.assertEqual((commit["revision"], commit["layers"]), (version["revision"], version["layers"]))

    def test_a_version_is_the_existing_image_with_the_version_in_it(self):
        tools = FakeTools()
        tools.add(f"sha-{A}", A, "sha256:first")
        code, out = self.publish(tools, "v1.2.3")
        self.assertEqual(0, code, out)
        self.assertEqual([("push", f"{REPOSITORY}:v1.2.3")], tools.changes)
        self.assertEqual("sha256:first", tools.tags[f"{REPOSITORY}:sha-{A}"]["digest"])
        self.assert_has_the_files_of_its_commit(tools)

    def test_a_version_with_other_files_than_the_tested_ones_is_not_pushed(self):
        tools = FakeTools()
        tools.add(f"sha-{A}", A)
        tools.version_changes_files = True
        code, out = self.add_version(tools)
        self.assertEqual(1, code)
        self.assertIn("same files", out)
        self.assertEqual([], tools.changes)

    def test_an_image_that_does_not_say_which_files_it_has_gets_no_version(self):
        tools = FakeTools()
        tools.add(f"sha-{A}", A)
        tools.tags[f"{REPOSITORY}:sha-{A}"]["layers"] = []
        self.assertEqual(1, self.add_version(tools)[0])
        self.assertEqual([], tools.changes)

    def test_a_version_that_arrives_differently_in_the_registry_fails(self):
        tools = FakeTools()
        tools.add(f"sha-{A}", A)
        tools.push_loses_files = True
        code, out = self.add_version(tools)
        self.assertEqual(1, code)
        self.assertIn("instead", out)

    def test_without_an_image_yet_the_tested_one_is_pushed_under_both(self):
        tools = FakeTools()
        self.assertEqual(0, self.publish(tools, "v1.2.3")[0])
        self.assertEqual([("push", f"{REPOSITORY}:sha-{A}"), ("push", f"{REPOSITORY}:v1.2.3")], tools.changes)
        self.assert_has_the_files_of_its_commit(tools)

    def test_the_same_version_on_the_same_commit_changes_nothing(self):
        tools = FakeTools()
        tools.add(f"sha-{A}", A)
        tools.add("v1.2.3", A)
        self.assertEqual(0, self.publish(tools, "v1.2.3")[0])
        self.assertEqual([], tools.changes)

    def test_a_version_of_another_commit_is_refused_before_anything_changes(self):
        tools = FakeTools(main=(A, B), head=B)
        tools.add("v1.2.3", A)
        code, out = self.publish(tools, "v1.2.3")
        self.assertEqual(1, code)
        self.assertIn("already published", out)
        self.assertEqual([], tools.changes)


    def test_without_a_tested_image_a_version_is_added_to_the_published_one(self):
        tools = FakeTools()
        tools.add(f"sha-{A}", A, "sha256:first")
        code, out = self.add_version(tools)
        self.assertEqual(0, code, out)
        self.assertEqual([("push", f"{REPOSITORY}:v1.2.3")], tools.changes)
        self.assert_has_the_files_of_its_commit(tools)

    def test_without_a_tested_image_a_commit_that_has_none_gets_no_version(self):
        tools = FakeTools(main=(A, B), head=B)
        tools.add(f"sha-{A}", A)
        code, out = self.add_version(tools)
        self.assertEqual(1, code)
        self.assertIn("not published", out)
        self.assertEqual([], tools.changes)

    def test_without_a_tested_image_neither_a_taken_version_nor_a_wrong_image_is_used(self):
        for tag, commit, reason in (("v1.2.3", A, "already published"), (f"sha-{B}", A, "holds an image of commit")):
            with self.subTest(reason):
                tools = FakeTools(main=(A, B), head=B)
                tools.add(f"sha-{B}", B)
                tools.add(tag, commit)
                code, out = self.add_version(tools)
                self.assertEqual(1, code)
                self.assertIn(reason, out)
                self.assertEqual([], tools.changes)


class MovingTagsTests(PublishTestCase):
    def move_tags(self, tools):
        return self.run_command(tools, "move-tags")

    def digest_of(self, tools, tag):
        return tools.tags[f"{REPOSITORY}:{tag}"]["digest"]

    def with_versions(self, *versions, without_image=()):
        """One commit on main with an image, and these versions, each with an image of its own."""
        tools = FakeTools()
        tools.add(f"sha-{A}", A)
        for version in versions:
            tools.add(version, A, f"sha256:{version}")
        tools.versions = [*versions, *without_image]
        return tools

    def test_a_tag_that_does_not_give_the_same_image_fails(self):
        tools = self.with_versions()
        tools.create_changes_digest = True
        code, out = self.move_tags(tools)
        self.assertEqual(1, code)
        self.assertIn("instead of", out)

    def test_dev_goes_to_the_newest_commit_that_has_an_image(self):
        tools = FakeTools(main=(A, B, C))
        tools.add(f"sha-{A}", A)
        tools.add(f"sha-{B}", B)
        self.assertEqual(0, self.move_tags(tools)[0])
        self.assertEqual(B, tools.tags[f"{REPOSITORY}:dev"]["revision"])

    def test_latest_goes_to_the_version_and_dev_to_the_newer_commit(self):
        tools = FakeTools(main=(A, B))
        tools.add(f"sha-{A}", A)
        tools.add(f"sha-{B}", B)
        tools.add("v1.2.3", A, "sha256:with-version")
        tools.add("latest", B)  # as it was until 2027-01-02
        tools.versions = ["v1.2.3"]
        self.assertEqual(0, self.move_tags(tools)[0])
        self.assertEqual("sha256:with-version", self.digest_of(tools, "latest"))
        self.assertEqual(B, tools.tags[f"{REPOSITORY}:dev"]["revision"])

    def test_a_run_for_an_older_commit_that_finishes_last_moves_nothing_back(self):
        tools = FakeTools(main=(A, B), head=A)
        for commit in (A, B):
            tools.add(f"sha-{commit}", commit)
        for tag, commit in (("v1.0.0", A), ("v1.1.0", B), ("latest", B)):
            tools.add(tag, commit, f"sha256:version-of-{commit[:8]}")
        tools.add("dev", B)
        tools.versions = ["v1.0.0", "v1.1.0"]
        self.assertEqual(0, self.move_tags(tools)[0])
        self.assertEqual([], tools.changes)

    def test_versions_are_compared_as_numbers(self):
        for lower, higher in (("v0.9.0", "v0.10.0"), ("v1.2.9", "v1.2.10"), ("v9.0.0", "v10.0.0"), ("v0.9.9", "v1.0.0")):
            for versions in ((lower, higher), (higher, lower)):
                with self.subTest(versions):
                    tools = self.with_versions(*versions)
                    self.assertEqual(0, self.move_tags(tools)[0])
                    self.assertEqual(f"sha256:{higher}", self.digest_of(tools, "latest"))

    def test_a_pre_release_and_other_tags_do_not_become_latest(self):
        tools = self.with_versions("v1.0.0", "v1.1.0-rc.1", "v2", "vfoo")
        self.assertEqual(0, self.move_tags(tools)[0])
        self.assertEqual("sha256:v1.0.0", self.digest_of(tools, "latest"))

    def test_a_version_whose_image_is_not_there_yet_is_left_to_its_own_run(self):
        tools = self.with_versions("v1.0.0", without_image=["v1.1.0"])
        self.assertEqual(0, self.move_tags(tools)[0])
        self.assertEqual("sha256:v1.0.0", self.digest_of(tools, "latest"))

    def test_without_any_version_there_is_no_latest(self):
        tools = self.with_versions(without_image=["v1.0.0"])
        code, out = self.move_tags(tools)
        self.assertEqual(0, code, out)
        self.assertEqual([("create", f"{REPOSITORY}:dev")], tools.changes)
        self.assertIn("No version", out)

    def test_a_registry_that_does_not_answer_moves_nothing(self):
        tools = self.with_versions("v1.0.0")
        tools.lookup_error = "ERROR: unexpected status 500"
        self.assertEqual(1, self.move_tags(tools)[0])
        self.assertEqual([], tools.changes)

    def test_no_image_at_all_fails_clearly(self):
        code, out = self.move_tags(FakeTools(main=(A, B)))
        self.assertEqual(1, code)
        self.assertIn("has an image", out)


class ValidateTests(PublishTestCase):
    def validate(self, name, ref_type="tag", tools=None):
        with tempfile.NamedTemporaryFile("r") as output:
            code, out = self.run_command(tools or FakeTools(), "validate", GITHUB_REF_TYPE=ref_type, GITHUB_REF_NAME=name,
                                         GITHUB_OUTPUT=output.name)
            return code, output.read(), out

    def test_versions_are_accepted(self):
        for tag in ("v1.2.3", "v0.1.0", "v10.20.30", "v1.0.0-rc.1", "v1.0.0-alpha-2"):
            with self.subTest(tag):
                code, output, _ = self.validate(tag)
                self.assertEqual(0, code)
                self.assertEqual(f"commit={A}\nversion={tag}\nhas-image=false\n", output)

    def test_a_version_of_a_published_commit_needs_no_check(self):
        tools = FakeTools(main=(A, B), head=A)
        tools.add(f"sha-{A}", A)
        code, output, out = self.validate("v1.2.3", tools=tools)
        self.assertEqual(0, code)
        self.assertEqual(f"commit={A}\nversion=v1.2.3\nhas-image=true\n", output)
        self.assertIn("passed every check", out)

    def test_every_check_runs_when_the_image_is_of_another_commit_or_the_registry_does_not_answer(self):
        another, silent = FakeTools(), FakeTools()
        another.add(f"sha-{A}", B)
        silent.add(f"sha-{A}", A)
        silent.lookup_error = "ERROR: unexpected status 500"
        for tools in (another, silent):
            code, output, out = self.validate("v1.2.3", tools=tools)
            self.assertEqual(0, code)
            self.assertIn("has-image=false\n", output)
            self.assertIn("every check runs", out.lower())

    def test_anything_else_is_refused(self):
        for tag in ("vfoo", "v1.2", "v1", "1.2.3", "v01.2.3", "v1.2.3+build", "v1.2.3-", "v1.2.3-01", "v1.2.3-a..b", "v1.2.3\n", "latest",
                    "v1.2.3-" + "a" * 130):
            with self.subTest(tag):
                code, output, out = self.validate(tag)
                self.assertEqual(1, code)
                self.assertEqual("", output)
                self.assertIn("not a version", out)

    def test_a_version_on_a_commit_outside_main_is_refused(self):
        code, output, out = self.validate("v1.2.3", tools=FakeTools(main=(A,), head=B))
        self.assertEqual(1, code)
        self.assertEqual("", output)
        self.assertIn("not on main", out)

    def test_a_push_to_main_has_no_version_and_is_always_checked(self):
        tools = FakeTools()
        tools.add(f"sha-{A}", A)
        code, output, _ = self.validate("main", ref_type="branch", tools=tools)
        self.assertEqual(0, code)
        self.assertEqual(f"commit={A}\nversion=\nhas-image=false\n", output)

    def test_another_branch_is_refused(self):
        self.assertEqual(1, self.validate("feature", ref_type="branch")[0])


if __name__ == "__main__":
    unittest.main()

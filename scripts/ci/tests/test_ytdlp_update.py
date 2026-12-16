"""Tests for ytdlp_update.py. Git runs for real on temporary repositories; GitHub is a fake that answers the gh commands."""

import contextlib
import io
import json
import os
import subprocess
import tempfile
import unittest
import unittest.mock
from datetime import datetime, timedelta, timezone
from pathlib import Path

import ytdlp_update as yu

OLD, NEW, NEWER = "2026.10.26", "2026.12.06", "2026.12.12"
DOCKERFILE = "FROM base\n# a comment about 2026.10.26\nARG YTDLP_VERSION={}\nRUN install ${{YTDLP_VERSION}}\n"
NOW = datetime(2026, 12, 20, 6, 0, tzinfo=timezone.utc)


class FakeGitHub:
    def __init__(self, test, origin):
        self.test = test
        self.origin = origin
        self.release = {"tag_name": NEW, "draft": False, "prerelease": False, "published_at": self.published(days=4),
                        "assets": [{"name": "yt-dlp_linux"}, {"name": "SHA2-256SUMS"}]}
        self.pulls = []
        self.conclusions = {yu.CHECK_BEFORE_MERGE: "success", yu.CHECK_AFTER_MERGE: "success"}
        self.before_merge = lambda: None
        self.polls = 0

    @staticmethod
    def published(**age):
        return (NOW - timedelta(**age)).strftime("%Y-%m-%dT%H:%M:%SZ")

    def branch_head(self):
        return self.test.git("rev-parse", yu.BRANCH, cwd=self.origin)

    def add_pull(self, version, state="OPEN", merged=False, fork=False):
        self.pulls.append({"number": len(self.pulls) + 1, "title": yu.title(version), "state": state,
                           "mergedAt": "2026-12-01T00:00:00Z" if merged else None, "isCrossRepository": fork})

    def __call__(self, *command, token=None):
        done = lambda out="", err="", code=0: subprocess.CompletedProcess([], code, out, err)
        match command[1:]:
            case ("api", "repos/yt-dlp/yt-dlp/releases/latest"):
                return done(json.dumps(self.release)) if self.release else done(err="HTTP 503", code=1)
            case ("api", path) if "/check-runs?" in path:
                self.polls += 1
                self.test.assertEqual("read-token", token)
                name = yu.CHECK_AFTER_MERGE if yu.CHECK_AFTER_MERGE in path else yu.CHECK_BEFORE_MERGE
                expected = self.merged_as if name == yu.CHECK_AFTER_MERGE else self.branch_head()
                self.test.assertIn(f"/commits/{expected}/", path)
                conclusion = self.conclusions[name]
                if conclusion == "absent":
                    return done(json.dumps({"check_runs": []}))
                # Still running on the first look.
                running = self.polls % 2 == 1 or conclusion == "running"
                return done(json.dumps({"check_runs": [{"status": "in_progress" if running else "completed",
                                                        "conclusion": None if running else conclusion, "html_url": "https://github.com/run"}]}))
            case ("pr", "list", "--head", yu.BRANCH, "--state", state, *_):
                return done(json.dumps([p for p in self.pulls if p["state"] == state.upper()]))
            case ("pr", "create", "--base", "main", "--head", yu.BRANCH, "--title", text, "--body", body):
                self.pulls.append({"number": len(self.pulls) + 1, "title": text, "state": "OPEN", "mergedAt": None, "isCrossRepository": False,
                                   "body": body})
                return done(f"https://github.com/example/winnow/pull/{len(self.pulls)}\n")
            case ("api", "-X", "PATCH", path, "-f", text, "-f", body):
                pull = self.pull(path.removeprefix("repos/example/winnow/pulls/"))
                pull["title"], pull["body"] = text.removeprefix("title="), body.removeprefix("body=")
                return done()
            case ("pr", "merge", number, "--squash", "--match-head-commit", commit, "--subject", subject, "--body", ""):
                self.before_merge()
                if commit != self.branch_head():
                    return done(err="Head branch was modified", code=1)
                self.test.land(subject, self.test.git("show", f"{commit}:Dockerfile", cwd=self.origin) + "\n")
                self.merged_as = self.test.git("rev-parse", "main", cwd=self.origin)
                self.pull(number)["state"] = "MERGED"
                return done()
            case ("pr", "view", number, "--json", "mergeCommit", "--jq", ".mergeCommit.oid"):
                self.test.assertEqual("MERGED", self.pull(number)["state"])
                return done(self.merged_as + "\n")
        raise AssertionError(f"Unexpected command {command}")

    def pull(self, number):
        return next(p for p in self.pulls if str(p["number"]) == str(number))


class UpdateTests(unittest.TestCase):
    def setUp(self):
        base = Path(self.enterContext(tempfile.TemporaryDirectory()))
        self.enterContext(unittest.mock.patch.dict(os.environ, {
            "GITHUB_REPOSITORY": "example/winnow", "READ_TOKEN": "read-token", "APP_SLUG": "updater",
            "GIT_CONFIG_GLOBAL": "/dev/null", "GIT_CONFIG_SYSTEM": "/dev/null"}))
        os.environ.pop("GITHUB_STEP_SUMMARY", None)
        os.environ.pop("GITHUB_ACTIONS", None)
        os.environ.pop("SKIP_WAIT", None)
        self.origin, self.owner, self.work = base / "origin.git", base / "owner", base / "work"
        self.git("init", "-q", "--bare", "-b", "main", str(self.origin), cwd=base)
        self.git("clone", "-q", str(self.origin), str(self.owner), cwd=base)
        self.land("first", DOCKERFILE.format(OLD), branch="main")
        self.github = FakeGitHub(self, self.origin)
        self.clock = 0.0
        self.now = NOW

    def git(self, *arguments, cwd):
        return subprocess.run(["git", "-c", "user.name=o", "-c", "user.email=o@example.com", *arguments], cwd=cwd, check=True,
                              capture_output=True, text=True).stdout.strip()

    def land(self, message, dockerfile, branch="main"):
        """A commit on main, as a merge by the owner or by the updater leaves it."""
        if self.git("ls-remote", "origin", branch, cwd=self.owner):
            self.git("fetch", "-q", "origin", cwd=self.owner)
            self.git("checkout", "-q", "-B", branch, f"origin/{branch}", cwd=self.owner)
        (self.owner / "Dockerfile").write_text(dockerfile)
        self.git("add", "Dockerfile", cwd=self.owner)
        self.git("commit", "-q", "-m", message, cwd=self.owner)
        self.git("push", "-q", "origin", f"HEAD:{branch}", cwd=self.owner)

    def update(self):
        subprocess.run(["rm", "-rf", str(self.work)], check=True)
        self.git("clone", "-q", str(self.origin), str(self.work), cwd=self.origin.parent)
        real = yu.run

        def run(*command, token=None):
            if command[0] == "gh":
                return self.github(*command, token=token)
            return real(*command, token=token)

        def sleep(seconds):
            self.clock += seconds

        out = io.StringIO()
        before = os.getcwd()
        os.chdir(self.work)
        try:
            with (unittest.mock.patch.object(yu, "run", run), unittest.mock.patch.object(yu.time, "sleep", sleep),
                  unittest.mock.patch.object(yu.time, "monotonic", lambda: self.clock),
                  unittest.mock.patch.object(yu, "now", lambda: self.now),
                  contextlib.redirect_stdout(out), contextlib.redirect_stderr(out)):
                return yu.main(), out.getvalue()
        finally:
            os.chdir(before)

    def pinned(self):
        return next(line for line in self.git("show", "main:Dockerfile", cwd=self.origin).splitlines() if line.startswith("ARG"))

    def branch_exists(self):
        return bool(self.git("branch", "--list", yu.BRANCH, cwd=self.origin))

    def assert_untouched(self):
        self.assertEqual(f"ARG YTDLP_VERSION={OLD}", self.pinned())

    def test_a_newer_release_is_proposed_merged_and_published(self):
        code, out = self.update()
        self.assertEqual(0, code, out)
        self.assertEqual(f"ARG YTDLP_VERSION={NEW}", self.pinned())
        self.assertIn("published", out)
        self.assertEqual("MERGED", self.github.pulls[0]["state"])
        changed = self.git("diff", "--numstat", "main~1", "main", cwd=self.origin)
        self.assertEqual("1\t1\tDockerfile", changed)

    def test_the_same_or_an_older_release_is_nothing_to_do(self):
        for tag in (OLD, "2026.03.17", "2025.12.31"):
            with self.subTest(tag):
                self.github.release["tag_name"] = tag
                code, out = self.update()
                self.assertEqual(0, code)
                self.assertIn("Nothing to do", out)
                self.assertFalse(self.branch_exists())

    def test_a_second_release_on_one_day_is_newer(self):
        self.assertLess(yu.parse("2026.10.26"), yu.parse("2026.10.26.1"))
        self.assertLess(yu.parse("2026.9.1"), yu.parse("2026.10.01"))

    def test_an_unexpected_release_name_stops_the_run(self):
        for tag in ("nightly", "2026.12", "2026.12.06; rm -rf /", "2026.12.06\nARG X=1", "v2026.12.06"):
            with self.subTest(tag):
                self.github.release["tag_name"] = tag
                self.assertEqual(1, self.update()[0])
                self.assertFalse(self.branch_exists())

    def test_an_incomplete_release_stops_the_run(self):
        self.github.release["assets"] = [{"name": "yt-dlp_linux"}]
        code, out = self.update()
        self.assertEqual(1, code)
        self.assertIn("SHA2-256SUMS", out)
        self.assertFalse(self.branch_exists())

    def test_unreachable_releases_stop_the_run(self):
        self.github.release = None
        code, out = self.update()
        self.assertEqual(1, code)
        self.assertIn("HTTP 503", out)

    def test_a_release_the_owner_has_undone_is_not_adopted_again(self):
        self.assertEqual(0, self.update()[0])
        self.land("Revert", DOCKERFILE.format(OLD))
        code, out = self.update()
        self.assertEqual(0, code)
        self.assertIn("undone", out)
        self.assert_untouched()

        self.github.release["tag_name"] = NEWER
        self.assertEqual(0, self.update()[0])
        self.assertEqual(f"ARG YTDLP_VERSION={NEWER}", self.pinned())

    def test_undoing_a_release_does_not_block_another_with_a_longer_name(self):
        self.land("by hand", DOCKERFILE.format(NEW + ".1"))
        self.land("Revert", DOCKERFILE.format(OLD))
        self.assertEqual(0, self.update()[0])
        self.assertEqual(f"ARG YTDLP_VERSION={NEW}", self.pinned())

    def test_a_release_declined_by_closing_its_pull_request_is_skipped(self):
        self.github.add_pull(NEW, state="CLOSED")
        code, out = self.update()
        self.assertEqual(0, code)
        self.assertIn("declined", out)
        self.assertFalse(self.branch_exists())

    def test_declining_one_release_does_not_decline_the_next(self):
        self.github.add_pull(NEW, state="CLOSED")
        self.github.release["tag_name"] = NEWER
        self.assertEqual(0, self.update()[0])
        self.assertEqual(f"ARG YTDLP_VERSION={NEWER}", self.pinned())

    def test_a_strangers_pull_request_with_the_same_name_is_ignored(self):
        self.github.add_pull(NEW, state="CLOSED", fork=True)
        self.github.add_pull(NEW, state="OPEN", fork=True)
        self.assertEqual(0, self.update()[0])
        self.assertEqual(["CLOSED", "OPEN", "MERGED"], [p["state"] for p in self.github.pulls])

    def test_failed_checks_leave_the_proposal_open_and_fail_the_run(self):
        self.github.conclusions[yu.CHECK_BEFORE_MERGE] = "failure"
        code, out = self.update()
        self.assertEqual(1, code)
        self.assertIn("https://github.com/run", out)
        self.assert_untouched()
        self.assertEqual("OPEN", self.github.pulls[0]["state"])

    def test_an_open_proposal_is_replaced_by_a_newer_release(self):
        self.github.conclusions[yu.CHECK_BEFORE_MERGE] = "failure"
        self.update()
        self.github.release["tag_name"] = NEWER
        self.github.conclusions[yu.CHECK_BEFORE_MERGE] = "success"
        self.assertEqual(0, self.update()[0])
        self.assertEqual([yu.title(NEWER)], [p["title"] for p in self.github.pulls])
        self.assertEqual(f"ARG YTDLP_VERSION={NEWER}", self.pinned())

    def test_a_failed_proposal_is_tried_again_on_the_current_main(self):
        self.github.conclusions[yu.CHECK_BEFORE_MERGE] = "failure"
        self.update()
        self.land("unrelated", DOCKERFILE.format(OLD) + "RUN more\n")
        self.github.conclusions[yu.CHECK_BEFORE_MERGE] = "success"
        self.assertEqual(0, self.update()[0])
        self.assertIn("RUN more", self.git("show", "main:Dockerfile", cwd=self.origin))
        self.assertEqual(1, len(self.github.pulls))

    def test_checks_that_never_start_or_never_end_time_out(self):
        for state in ("absent", "running"):
            with self.subTest(state):
                self.github.conclusions[yu.CHECK_BEFORE_MERGE] = state
                code, out = self.update()
                self.assertEqual(1, code)
                self.assertIn("did not finish", out)
                self.assert_untouched()

    def test_only_success_counts(self):
        for conclusion in ("cancelled", "skipped", "neutral", "timed_out", "action_required"):
            with self.subTest(conclusion):
                self.github.conclusions[yu.CHECK_BEFORE_MERGE] = conclusion
                self.assertEqual(1, self.update()[0])
                self.assert_untouched()

    def test_a_commit_added_by_someone_else_is_not_merged(self):
        self.github.before_merge = lambda: self.land("extra", "FROM evil\n", branch=yu.BRANCH)
        code, out = self.update()
        self.assertEqual(1, code)
        self.assertIn("modified", out)
        self.assert_untouched()

    def test_a_failed_publish_after_the_merge_fails_the_run(self):
        self.github.conclusions[yu.CHECK_AFTER_MERGE] = "failure"
        code, out = self.update()
        self.assertEqual(1, code)
        self.assertIn(yu.CHECK_AFTER_MERGE, out)
        self.assertEqual(f"ARG YTDLP_VERSION={NEW}", self.pinned())

    def test_a_dockerfile_without_exactly_one_version_line_stops_the_run(self):
        for dockerfile in ("FROM base\n", DOCKERFILE.format(OLD) + f"ARG YTDLP_VERSION={OLD}\n"):
            with self.subTest(dockerfile):
                self.land("odd", dockerfile)
                code, out = self.update()
                self.assertEqual(1, code)
                self.assertFalse(self.branch_exists())

    def test_a_change_to_anything_else_is_refused(self):
        with self.assertRaises(yu.Failed):
            yu.require_only_the_version("1\t1\tDockerfile\n1\t0\tother.txt")
        with self.assertRaises(yu.Failed):
            yu.require_only_the_version("2\t2\tDockerfile")

    def test_a_release_younger_than_three_days_waits(self):
        self.github.release["published_at"] = self.github.published(days=2, hours=23)
        code, out = self.update()
        self.assertEqual(0, code, out)
        self.assertIn(f"Waiting: yt-dlp {NEW}", out)
        self.assertIn("2026-12-20 07:00 UTC", out)
        self.assertFalse(self.branch_exists())
        self.assert_untouched()

    def test_a_waiting_release_is_adopted_once_it_is_three_days_old(self):
        self.github.release["published_at"] = self.github.published(days=1)
        self.assertIn("Waiting", self.update()[1])
        self.now += timedelta(days=2)
        code, out = self.update()
        self.assertEqual(0, code, out)
        self.assertEqual(f"ARG YTDLP_VERSION={NEW}", self.pinned())
        self.assertNotIn("wait", self.github.pulls[0]["body"])

    def test_a_newer_release_during_the_wait_starts_its_own_wait(self):
        self.github.release["published_at"] = self.github.published(days=2)
        self.update()
        self.now += timedelta(days=2)
        self.github.release.update(tag_name=NEWER, published_at=self.github.published(hours=1))
        self.assertIn(f"Waiting: yt-dlp {NEWER}", self.update()[1])
        self.assert_untouched()

    def test_the_owner_can_skip_the_wait(self):
        self.github.release["published_at"] = self.github.published(hours=1)
        with unittest.mock.patch.dict(os.environ, {"SKIP_WAIT": "true"}):
            code, out = self.update()
        self.assertEqual(0, code, out)
        self.assertEqual(f"ARG YTDLP_VERSION={NEW}", self.pinned())
        self.assertIn("skipped the wait", self.github.pulls[0]["body"])
        self.assertIn("skipped the wait", out)

    def test_only_true_skips_the_wait(self):
        self.github.release["published_at"] = self.github.published(hours=1)
        for value in ("", "false", "1", "yes", "True"):
            with self.subTest(value), unittest.mock.patch.dict(os.environ, {"SKIP_WAIT": value}):
                self.assertIn("Waiting", self.update()[1])
                self.assert_untouched()

    def test_a_declined_release_is_skipped_and_not_waited_for(self):
        self.github.release["published_at"] = self.github.published(hours=1)
        self.github.add_pull(NEW, state="CLOSED")
        self.assertIn("declined", self.update()[1])

    def test_a_release_without_a_valid_publication_time_stops_the_run(self):
        for published in (None, "", "yesterday", "2026-12-19T06:00:00"):
            with self.subTest(published):
                self.github.release["published_at"] = published
                code, out = self.update()
                self.assertEqual(1, code)
                self.assertIn("publication time", out)
                self.assertFalse(self.branch_exists())

    def test_the_wait_is_three_days(self):
        self.assertEqual(timedelta(days=3), yu.ADOPT_AFTER)

    def test_the_outcome_is_written_to_the_job_summary(self):
        with tempfile.NamedTemporaryFile("r") as summary, unittest.mock.patch.dict(os.environ, {"GITHUB_STEP_SUMMARY": summary.name}):
            self.github.release["tag_name"] = OLD
            self.update()
            self.assertIn("Nothing to do", summary.read())


if __name__ == "__main__":
    unittest.main()

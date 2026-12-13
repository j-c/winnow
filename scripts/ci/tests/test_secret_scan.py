"""Tests for scripts/secret-scan.sh: it must not pass when gitleaks did not scan anything. Docker is replaced by a stub."""

import os
import subprocess
import tempfile
import unittest
from pathlib import Path

SCRIPT = Path(__file__).resolve().parents[2] / "secret-scan.sh"


class SecretScanTests(unittest.TestCase):
    def scan(self, output, code=0):
        with tempfile.TemporaryDirectory() as folder:
            git = Path(folder, "git")
            git.write_text("#!/bin/sh\necho false\n")  # "is this clone shallow?"
            docker = Path(folder, "docker")
            docker.write_text(f"#!/bin/sh\ncat <<'LOG' >&2\n{output}\nLOG\nexit {code}\n")
            for stub in (git, docker):
                stub.chmod(0o755)
            env = {**os.environ, "PATH": f"{folder}:{os.environ['PATH']}"}
            return subprocess.run([str(SCRIPT)], env=env, capture_output=True, text=True, check=False).returncode

    def test_a_clean_history_passes(self):
        self.assertEqual(0, self.scan("INF \x1b[1m120 commits scanned.\x1b[0m\nINF no leaks found"))

    def test_a_leak_fails(self):
        self.assertNotEqual(0, self.scan("INF 12 commits scanned.\nWRN leaks found: 1", code=1))

    def test_a_scan_of_nothing_fails_although_gitleaks_reports_success(self):
        self.assertNotEqual(0, self.scan("ERR [git] fatal: not a git repository\nINF 0 commits scanned.\nINF no leaks found"))

    def test_a_scan_that_git_cut_short_fails(self):
        self.assertNotEqual(0, self.scan("ERR [git] fatal: bad object\nINF 7 commits scanned.\nINF no leaks found"))

    def test_output_without_a_count_fails(self):
        self.assertNotEqual(0, self.scan("INF no leaks found"))


if __name__ == "__main__":
    unittest.main()

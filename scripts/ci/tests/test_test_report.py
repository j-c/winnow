"""Tests for test_report.py. The TRX samples have the shape xUnit v3 writes (checked against real files)."""

import contextlib
import io
import os
import tempfile
import unittest
import unittest.mock
from pathlib import Path
from xml.sax.saxutils import escape, quoteattr

import test_report as tr

PROJECTS = ["Winnow.Core.Tests", "Winnow.E2E.Tests", "Winnow.Infrastructure.Tests"]
ENGINES = ["chromium", "firefox"]
LIVE = "Set WINNOW_LIVE_LLM=1 to run live provider tests."
NO_POSTGRES = "Set WINNOW_TEST_POSTGRES to run the PostgreSQL persistence tests."
NO_BROWSER = "Playwright's firefox is not available: Executable doesn't exist"


def passed(name):
    return f'<UnitTestResult testName={quoteattr(name)} outcome="Passed" />'


def skipped(name, reason):
    return (f'<UnitTestResult testName={quoteattr(name)} outcome="NotExecuted"><Output><StdOut>{escape(reason)}</StdOut>'
            "</Output></UnitTestResult>")


def failed(name, message, stack="at Some.Test() in file.cs:line 1", outcome="Failed"):
    return (f'<UnitTestResult testName={quoteattr(name)} outcome="{outcome}"><Output><ErrorInfo><Message>{escape(message)}</Message>'
            f"<StackTrace>{escape(stack)}</StackTrace></ErrorInfo></Output></UnitTestResult>")


class ReportTests(unittest.TestCase):
    def setUp(self):
        self.dir = Path(self.enterContext(tempfile.TemporaryDirectory()))
        self.trx("Winnow.Core.Tests", passed("Core.A"), passed("Core.B"))
        self.trx("Winnow.Infrastructure.Tests", passed("X.PostgresPersistenceTests.Saves"), passed("X.PostgresItemQueueTests.Claims"),
                 skipped("X.Live", LIVE))
        self.trx("Winnow.E2E.Tests", *(passed(f'E2E.Home(engine: \\"{e}\\", screen: \\"phone\\")') for e in ENGINES))
        self.coverage = self.dir / "Summary.txt"
        self.coverage.write_text("Summary\n  Line coverage: 97.4%\n  Covered lines: 1\n")

    def trx(self, project, *results, outcome="Completed"):
        (self.dir / f"{project}.trx").write_text(
            f'<?xml version="1.0"?><TestRun xmlns="{tr.NAMESPACE}"><Results>{"".join(results)}</Results>'
            f'<ResultSummary outcome="{outcome}" /></TestRun>', encoding="utf-8")

    def report(self, **options):
        return tr.build_report(self.dir, PROJECTS, **{"coverage_summary": self.coverage, "floor": 90.0, "engines": ENGINES} | options)

    def junit(self, *cases):
        path = self.dir / "interface.xml"
        path.write_text(f'<testsuites><testsuite name="tests/live.test.ts">{"".join(cases)}</testsuite></testsuites>', encoding="utf-8")
        return path

    def assert_fails_with(self, text):
        markdown, reasons = self.report()
        self.assertTrue(any(text in r for r in reasons), reasons)
        self.assertIn("❌", markdown.splitlines()[0])
        return markdown

    def test_a_good_run_shows_totals_per_project_overall_and_coverage(self):
        markdown, reasons = self.report()
        self.assertEqual([], reasons)
        self.assertIn("✅", markdown.splitlines()[0])
        self.assertIn("| Winnow.Core.Tests | 2 | 0 | 0 |", markdown)
        self.assertIn("| Winnow.Infrastructure.Tests | 2 | 0 | 1 |", markdown)
        self.assertIn("| **Total** | **6** | **0** | **1** |", markdown)
        self.assertIn("97.4%", markdown)
        self.assertIn("90%", markdown)

    def test_an_allowed_skip_is_listed_with_its_reason(self):
        markdown, _ = self.report()
        self.assertIn("X.Live", markdown)
        self.assertIn(LIVE, markdown)

    def test_a_test_for_an_engine_of_another_job_may_be_skipped(self):
        self.trx("Winnow.E2E.Tests", passed('E2E.Home(engine: \\"firefox\\")'),
                 skipped("E2E.OnlyChromium", "Runs only in chromium, which was not chosen."))
        markdown, reasons = self.report(engines=["firefox"])
        self.assertEqual([], reasons)
        self.assertIn("E2E.OnlyChromium", markdown)

    def test_a_failed_test_is_shown_with_its_error(self):
        self.trx("Winnow.Core.Tests", failed("Core.A", "Expected: 1\nActual: 2"), outcome="Failed")
        markdown = self.assert_fails_with("1 test failed")
        self.assertIn("`Core.A`", markdown)
        self.assertIn("Expected: 1\nActual: 2", markdown)
        self.assertIn("file.cs:line 1", markdown)

    def test_outcomes_other_than_passed_or_skipped_count_as_failed(self):
        for outcome in ("Error", "Timeout", "Aborted"):
            with self.subTest(outcome):
                self.trx("Winnow.Core.Tests", failed("Core.A", "x", outcome=outcome))
                self.assert_fails_with("1 test failed")

    def test_a_run_that_failed_without_a_failed_test_still_fails(self):
        self.trx("Winnow.Core.Tests", passed("Core.A"), outcome="Failed")
        self.assert_fails_with("Winnow.Core.Tests did not complete")

    def test_missing_postgres_fails_and_names_the_tests(self):
        self.trx("Winnow.Infrastructure.Tests", passed("X.FactoryTests.Creates_the_Postgres_context"), skipped("X.PostgresItemQueueTests.Claims", NO_POSTGRES),
                 skipped("X.PostgresPersistenceTests.Saves", NO_POSTGRES))
        markdown = self.assert_fails_with("No PostgreSQL test passed")
        self.assert_fails_with("2 tests were skipped for a reason that is not allowed")
        self.assertIn("X.PostgresItemQueueTests.Claims", markdown)
        self.assertIn(NO_POSTGRES, markdown)

    def test_missing_browser_fails(self):
        self.trx("Winnow.E2E.Tests", skipped("E2E.Home", NO_BROWSER))
        self.assert_fails_with("No browser test passed")

    def test_every_engine_must_have_run(self):
        self.trx("Winnow.E2E.Tests", passed('E2E.Home(engine: \\"chromium\\")'), skipped('E2E.Home(engine: \\"firefox\\")', NO_BROWSER))
        _, reasons = self.report()
        self.assertIn("No browser test passed in firefox", reasons)
        self.assertFalse(any("chromium" in r for r in reasons), reasons)

    def test_the_code_without_browser_tests_can_be_reported_alone(self):
        (self.dir / "Winnow.E2E.Tests.trx").unlink()
        markdown, reasons = tr.build_report(
            self.dir, ["Winnow.Core.Tests", "Winnow.Infrastructure.Tests"], coverage_summary=self.coverage, floor=90.0)
        self.assertEqual([], reasons)
        self.assertNotIn("E2E", markdown)

    def test_one_engine_can_be_reported_alone_and_then_has_no_coverage(self):
        self.trx("Winnow.E2E.Tests", passed('E2E.Home(engine: \\"webkit\\")'))
        markdown, reasons = tr.build_report(self.dir, ["Winnow.E2E.Tests"], engines=["webkit"])
        self.assertEqual([], reasons)
        self.assertNotIn("coverage", markdown.lower())

    def test_the_tests_of_the_interface_are_part_of_the_report(self):
        file = self.junit('<testcase name="a lost connection &gt; is noticed" />', '<testcase name="b"><skipped /></testcase>')
        self.assertIn("1 test was skipped for a reason that is not allowed", self.report(interface=file)[1])

        file = self.junit('<testcase name="a" />', '<testcase name="b"><failure message="expected 1 to be 2">at live.test.ts:3</failure></testcase>')
        markdown, reasons = self.report(interface=file)
        self.assertEqual(["1 test failed"], reasons)
        self.assertIn("| Interface (Vitest) | 1 | 1 | 0 |", markdown)
        self.assertIn("expected 1 to be 2", markdown)
        self.assertIn("live.test.ts:3", markdown)

    def test_missing_tests_of_the_interface_fail(self):
        self.assertIn("Interface (Vitest) has no test results", self.report(interface=self.dir / "nothing.xml")[1])
        self.assertIn("Interface (Vitest) has no test results", self.report(interface=self.junit())[1])

    def test_groups_that_vanish_without_a_skip_fail_too(self):
        self.trx("Winnow.Infrastructure.Tests", passed("X.Other"))
        self.trx("Winnow.E2E.Tests")
        self.assert_fails_with("No PostgreSQL test passed")
        self.assert_fails_with("No browser test passed")

    def test_a_project_without_a_report_fails(self):
        (self.dir / "Winnow.Core.Tests.trx").unlink()
        self.assert_fails_with("Winnow.Core.Tests has no test results")

    def test_a_damaged_file_fails_with_a_clear_message(self):
        (self.dir / "Winnow.Core.Tests.trx").write_text("<TestRun")
        self.assert_fails_with("Winnow.Core.Tests.trx cannot be read")

    def test_coverage_below_the_floor_fails_and_at_the_floor_passes(self):
        self.coverage.write_text("Line coverage: 89.9%")
        self.assert_fails_with("Line coverage 89.9% is below the floor of 90%")
        self.coverage.write_text("Line coverage: 90%")
        self.assertEqual([], self.report()[1])

    def test_missing_coverage_fails(self):
        for content in (None, "nothing here"):
            with self.subTest(content):
                self.coverage.unlink(missing_ok=True)
                if content:
                    self.coverage.write_text(content)
                self.assertIn("not measured", self.assert_fails_with("Line coverage was not measured"))

    def test_error_text_cannot_break_out_of_its_block(self):
        self.trx("Winnow.Core.Tests", failed("Core.`A`\n# big", "```\n# not a heading\n````"))
        lines = self.report()[0].splitlines()
        fence = next(line for line in lines if line.startswith("`````"))
        inside = lines[lines.index(fence) + 1:lines.index(fence, lines.index(fence) + 1)]
        self.assertIn("# not a heading", inside)
        self.assertFalse(any(line.startswith("# big") for line in lines))

    def test_a_very_long_error_is_shortened(self):
        self.trx("Winnow.Core.Tests", failed("Core.A", "x" * 100_000))
        markdown = self.report()[0]
        self.assertLess(len(markdown), 10_000)
        self.assertIn("shortened", markdown)

    def test_thousands_of_failures_stay_below_the_limit_and_say_what_is_left_out(self):
        self.trx("Winnow.Core.Tests", *(failed(f"Core.Test{i}", "ü" * 3000) for i in range(3000)))
        markdown, reasons = self.report()
        self.assertLess(len(markdown.encode()), 1024 * 1024)
        self.assertIn("3000 tests failed", " ".join(reasons))
        self.assertIn("more are in the test results artifact", markdown)

    def run_main(self, **env):
        out = io.StringIO()
        arguments = ["--results", str(self.dir), "--coverage", str(self.coverage), "--floor", "90"]
        for engine in ENGINES:
            arguments += ["--engine", engine]
        for project in PROJECTS:
            arguments += ["--project", project]
        with contextlib.redirect_stdout(out), unittest.mock.patch.dict(os.environ, env, clear=True):
            return tr.main(arguments), out.getvalue()

    def test_the_command_writes_the_summary_and_returns_the_result(self):
        summary = self.dir / "summary.md"
        summary.write_text("earlier\n")
        code, _ = self.run_main(GITHUB_STEP_SUMMARY=str(summary), GITHUB_ACTIONS="true")
        self.assertEqual(0, code)
        self.assertTrue(summary.read_text().startswith("earlier\n"))
        self.assertIn("**Total**", summary.read_text())

        self.coverage.write_text("Line coverage: 1%")
        code, out = self.run_main(GITHUB_STEP_SUMMARY=str(summary), GITHUB_ACTIONS="true")
        self.assertEqual(1, code)
        self.assertIn("::error title=Tests::Line coverage 1%25 is below", out)

    def test_the_command_prints_the_report_when_there_is_no_summary(self):
        code, out = self.run_main()
        self.assertEqual(0, code)
        self.assertIn("**Total**", out)
        self.assertNotIn("::error", out)


if __name__ == "__main__":
    unittest.main()

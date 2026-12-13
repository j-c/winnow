#!/usr/bin/env python3
"""Turns the test results and the coverage summary into one readable report, and decides whether the run is good enough.

Written to the GitHub job summary when there is one, otherwise printed. Exits with 1 when a test failed, when a test was skipped
for a reason that is not allowed, when an expected project or group of tests did not run, or when coverage is missing or too low.
"""

import argparse
import os
import re
import sys
import xml.etree.ElementTree as ET
from dataclasses import dataclass, field
from pathlib import Path

NAMESPACE = "http://microsoft.com/schemas/VisualStudio/TeamTest/2010"

# The only reasons for which a test may be skipped. Anything else means that something is missing from the environment.
ALLOWED_SKIPS = (
    "Set WINNOW_LIVE_LLM=1 to run live provider tests.",
    "This provider's API always returns token counts.",
)
BROWSER_PROJECT = "Winnow.E2E.Tests"
# The classes that talk to a server; tests elsewhere also have "Postgres" in their names.
POSTGRES_CLASS = re.compile(r"\.Postgres\w*Tests\.")

# GitHub accepts 1 MiB per step.
MAX_BYTES = 900_000
MAX_ERROR = 3_000


@dataclass
class Test:
    name: str
    outcome: str
    text: str = ""


@dataclass
class Project:
    name: str
    tests: list[Test] = field(default_factory=list)
    problem: str | None = None

    def having(self, outcome):
        return [t for t in self.tests if t.outcome == outcome]


def read_project(folder, name):
    path = folder / f"{name}.trx"
    if not path.is_file():
        return Project(name, problem=f"{name} has no test results")
    try:
        root = ET.parse(path).getroot()
    except ET.ParseError as error:
        return Project(name, problem=f"{path.name} cannot be read: {error}")

    ns = {"t": NAMESPACE}
    project = Project(name)
    for result in root.iterfind(".//t:UnitTestResult", ns):
        outcome = {"Passed": "passed", "NotExecuted": "skipped"}.get(result.get("outcome"), "failed")
        if outcome == "failed":
            parts = [result.findtext(f"t:Output/t:ErrorInfo/t:{part}", "", ns) for part in ("Message", "StackTrace")]
            text = "\n".join(p for p in parts if p)
        else:
            text = result.findtext("t:Output/t:StdOut", "", ns).strip() if outcome == "skipped" else ""
        project.tests.append(Test(result.get("testName", "?"), outcome, text))

    summary = root.find("t:ResultSummary", ns)
    if not project.having("failed") and (summary is None or summary.get("outcome") != "Completed"):
        project.problem = f"{name} did not complete, although no test is marked as failed"
    return project


def read_coverage(path):
    match = re.search(r"Line coverage: ([0-9.]+)%", path.read_text(encoding="utf-8")) if path.is_file() else None
    return float(match.group(1)) if match else None


def plural(count, one, many):
    return f"{count} {one if count == 1 else many}"


def longest_backticks(text):
    return max((len(run) for run in re.findall("`+", text)), default=0)


def inline(text):
    """Inline code on one line, whatever the text contains."""
    text = " ".join(text.split())
    fence = "`" * (longest_backticks(text) + 1)
    space = " " if "`" in text else ""
    return f"{fence}{space}{text}{space}{fence}"


def block(text):
    if len(text) > MAX_ERROR:
        text = text[:MAX_ERROR] + "\n[shortened; the test results artifact has everything]"
    fence = "`" * max(3, longest_backticks(text) + 1)
    return f"{fence}\n{text}\n{fence}"


def find_problems(projects, coverage, floor):
    tests = [t for p in projects for t in p.tests]
    reasons = [p.problem for p in projects if p.problem]
    if count := sum(t.outcome == "failed" for t in tests):
        reasons.append(f"{plural(count, 'test', 'tests')} failed")
    if count := sum(t.outcome == "skipped" and t.text not in ALLOWED_SKIPS for t in tests):
        reasons.append(f"{plural(count, 'test was', 'tests were')} skipped for a reason that is not allowed")
    if not any(t.outcome == "passed" and POSTGRES_CLASS.search(t.name) for t in tests):
        reasons.append("No PostgreSQL test passed")
    if not any(p.name == BROWSER_PROJECT and p.having("passed") for p in projects):
        reasons.append("No browser test passed")
    if coverage is None:
        reasons.append("Line coverage was not measured")
    elif coverage < floor:
        reasons.append(f"Line coverage {coverage:g}% is below the floor of {floor:g}%")
    return reasons


def build_report(results, coverage_summary, floor, project_names):
    """Returns the Markdown and the reasons to fail (none when the run is good)."""
    projects = [read_project(results, name) for name in project_names]
    coverage = read_coverage(coverage_summary)
    reasons = find_problems(projects, coverage, floor)

    head = ["## ❌ Tests failed" if reasons else "## ✅ Tests passed", ""]
    head += [f"- {reason}" for reason in reasons]
    head += ["", "| Project | Passed | Failed | Skipped |", "|---|---:|---:|---:|"]
    totals = [0, 0, 0]
    for project in projects:
        counts = [len(project.having(o)) for o in ("passed", "failed", "skipped")]
        totals = [a + b for a, b in zip(totals, counts)]
        head.append(f"| {project.name} | {counts[0]} | {counts[1]} | {counts[2]} |")
    head.append("| **Total** | " + " | ".join(f"**{t}**" for t in totals) + " |")
    measured = "not measured" if coverage is None else f"{coverage:g}%"
    head += ["", f"**Line coverage**: {measured} (floor {floor:g}%)", ""]

    entries = []
    failed = [t for p in projects for t in p.having("failed")]
    skipped = sorted((t for p in projects for t in p.having("skipped")), key=lambda t: t.text in ALLOWED_SKIPS)
    for index, test in enumerate(failed):
        entries.append(("### Failed tests\n\n" if index == 0 else "") + f"{inline(test.name)}\n\n{block(test.text or 'No error text.')}\n")
    for index, test in enumerate(skipped):
        allowed = "allowed" if test.text in ALLOWED_SKIPS else "**not allowed**"
        entries.append(("### Skipped tests\n\n" if index == 0 else "") + f"- {inline(test.name)} ({allowed}): {inline(test.text or 'no reason given')}")

    lines, size = ["\n".join(head)], 0
    for index, entry in enumerate(entries):
        size += len(entry.encode()) + 1
        if size > MAX_BYTES:
            lines.append(f"\n{len(entries) - index} more are in the test results artifact.")
            break
        lines.append(entry)
    return "\n".join(lines) + "\n", reasons


def main(arguments=None):
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--results", type=Path, required=True, help="folder with one <project>.trx per project")
    parser.add_argument("--coverage", type=Path, required=True, help="the text summary of the coverage report")
    parser.add_argument("--floor", type=float, required=True)
    parser.add_argument("--project", action="append", required=True, help="a project that must have results; repeat for each")
    options = parser.parse_args(arguments)

    markdown, reasons = build_report(options.results, options.coverage, options.floor, options.project)
    if target := os.environ.get("GITHUB_STEP_SUMMARY"):
        with open(target, "a", encoding="utf-8") as summary:
            summary.write(markdown)
    else:
        print(markdown)
    if os.environ.get("GITHUB_ACTIONS"):
        for reason in reasons:
            message = reason.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")
            print(f"::error title=Tests::{message}")
    return 1 if reasons else 0


if __name__ == "__main__":
    sys.exit(main())

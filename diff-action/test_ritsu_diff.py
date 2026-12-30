"""CLI regression tests using a real Git diff and MSBuild-style logs."""
import os
from pathlib import Path
import subprocess
import sys
import tempfile
import unittest

SCRIPT = Path(__file__).with_name("ritsu_diff.py").resolve()


class DiffTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.addCleanup(self.temp.cleanup)
        self.root = Path(self.temp.name).resolve()
        self.git("init")
        self.git("config", "user.name", "Test")
        self.git("config", "user.email", "test@example.com")
        self.source = self.root / "Example.cs"
        self.source.write_text("old line\n", encoding="utf-8")
        self.git("add", ".")
        self.git("commit", "-m", "base")
        self.base = self.git("rev-parse", "HEAD").strip()
        self.source.write_text("old line\nchanged line\n", encoding="utf-8")
        self.git("add", ".")
        self.git("commit", "-m", "change")

    def git(self, *args):
        return subprocess.run(["git", *args], cwd=self.root, check=True,
                              capture_output=True, text=True).stdout

    def run_check(self, log, *args):
        return subprocess.run(
            [sys.executable, str(SCRIPT), "--base", self.base, "--log", "-", *args],
            cwd=self.root, input=log, capture_output=True, text=True,
            env={**os.environ, "GITHUB_ACTIONS": "true"})

    def diagnostic(self, level="warning", line=2, rule="AI006"):
        return f"{self.source}({line},3): {level} {rule}: example [Project.csproj]\n"

    def test_aliased_checkout_path(self):
        alias = self.root / "checkout"
        try:
            alias.symlink_to(self.root, target_is_directory=True)
        except OSError as exc:
            self.skipTest(str(exc))
        self.source = alias / "Example.cs"
        result = self.run_check(self.diagnostic())
        self.assertIn("::warning file=Example.cs", result.stdout)

    def test_default_fails_for_warning_and_error(self):
        for level in ("warning", "error"):
            with self.subTest(level=level):
                self.assertEqual(1, self.run_check(self.diagnostic(level)).returncode)

    def test_error_threshold_still_annotates_warnings(self):
        result = self.run_check(self.diagnostic(), "--fail-on", "error")
        self.assertEqual(0, result.returncode)
        self.assertIn("::warning file=Example.cs", result.stdout)

    def test_error_threshold_fails_and_preserves_severity(self):
        result = self.run_check(self.diagnostic() + self.diagnostic("error"), "--fail-on", "error")
        self.assertEqual(1, result.returncode)
        self.assertIn("::warning file=Example.cs", result.stdout)
        self.assertIn("::error file=Example.cs", result.stdout)

    def test_no_fail_overrides_both_thresholds(self):
        for threshold in ("warning", "error"):
            with self.subTest(threshold=threshold):
                result = self.run_check(self.diagnostic("error"), "--fail-on", threshold, "--no-fail")
                self.assertEqual(0, result.returncode)
                self.assertIn("::error file=Example.cs", result.stdout)

    def test_unchanged_lines_and_other_prefixes_do_not_fail(self):
        result = self.run_check(self.diagnostic("error", line=1) + self.diagnostic("error", rule="CS1234"))
        self.assertEqual(0, result.returncode)
        self.assertNotIn("::error", result.stdout)
        self.assertEqual(1, self.run_check(self.diagnostic("error", rule="CS1234"), "--prefixes", "*").returncode)

    def test_annotate_error_lists_warnings_without_annotating_them(self):
        result = self.run_check(self.diagnostic() + self.diagnostic("error", rule="AI007"), "--annotate", "error")
        self.assertEqual(1, result.returncode)
        self.assertIn("Example.cs(2,3): AI006", result.stdout)
        self.assertNotIn("::warning", result.stdout)
        self.assertIn("::error file=Example.cs", result.stdout)

    def test_annotate_does_not_change_the_failure_threshold(self):
        self.assertEqual(1, self.run_check(self.diagnostic(), "--annotate", "error").returncode)

    def test_build_errors_are_annotated_without_failing_the_check(self):
        log = self.diagnostic("error", rule="CS1002") + self.diagnostic("error", line=1) \
            + self.diagnostic(rule="CS0168") + self.diagnostic(line=1)
        result = self.run_check(log, "--annotate-build-errors")
        self.assertEqual(0, result.returncode)
        self.assertEqual(2, result.stdout.count("::error file=Example.cs"))
        self.assertNotIn("::warning", result.stdout)
        self.assertIn("0 diagnostic(s)", result.stdout)
        self.assertIn("2 other build error(s)", result.stdout)

    def test_duplicate_build_output_is_reported_once(self):
        result = self.run_check(self.diagnostic("error") * 2)
        self.assertEqual(1, result.stdout.count("::error"))
        self.assertIn("1 diagnostic(s)", result.stdout)

    def test_empty_log_succeeds(self):
        self.assertEqual(0, self.run_check("").returncode)

    def test_invalid_threshold_is_rejected(self):
        self.assertEqual(2, self.run_check("", "--fail-on", "invalid").returncode)


if __name__ == "__main__":
    unittest.main()

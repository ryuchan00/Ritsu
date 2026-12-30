"""Run the steps of action.yml in order, the way the runner does, against a real Git diff."""
import os
from pathlib import Path
import re
import shutil
import subprocess
import sys
import tempfile
import unittest

import yaml

ACTION = Path(__file__).with_name("action.yml").resolve()


@unittest.skipIf(sys.platform == "win32", "bash on the Windows runner cannot use the Windows paths")
class ActionTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.temp = Path(temp.name).resolve()
        self.root = self.temp / "repo"
        self.root.mkdir()
        self.git("init")
        self.git("config", "user.name", "Test")
        self.git("config", "user.email", "test@example.com")
        self.commit("old line\n")
        self.base = self.git("rev-parse", "HEAD").strip()
        self.commit("old line\nchanged line\n")

    def git(self, *args):
        return subprocess.run(["git", *args], cwd=self.root, check=True, capture_output=True, text=True).stdout

    def commit(self, text):
        (self.root / "Example.cs").write_text(text, encoding="utf-8")
        self.git("add", ".")
        self.git("commit", "-m", "commit")

    def build(self, exit_code, *diagnostics):
        """A build command that prints (level, line, id) diagnostics and exits with exit_code."""
        lines = [f"echo '{self.root}/Example.cs({line},3): {level} {rule}: example [App.csproj]'"
                 for level, line, rule in diagnostics]
        return "\n".join([*lines, f"exit {exit_code}"])

    def run_action(self, build_command, **inputs):
        """Returns (succeeded, output). Supports only the expressions action.yml uses."""
        action = yaml.safe_load(ACTION.read_text(encoding="utf-8"))
        values = {f"inputs.{name}": str(spec["default"]) for name, spec in action["inputs"].items()}
        values["inputs.build-command"] = build_command
        values.update({f"inputs.{name.replace('_', '-')}": value for name, value in inputs.items()})
        values["inputs.base || format('origin/{0}', github.base_ref)"] = self.base
        values["github.action_path"] = str(ACTION.parent)

        def expand(text):
            return re.sub(r"\$\{\{\s*(.*?)\s*\}\}", lambda m: values[m.group(1)], text)

        succeeded, output = True, ""
        for index, step in enumerate(action["runs"]["steps"]):
            condition = step.get("if", "success()")
            self.assertIn(condition, ("success()", "always()"))
            if not succeeded and condition != "always()":
                continue
            script = self.temp / f"step{index}.sh"
            script.write_text(expand(step["run"]), encoding="utf-8")
            step_output = self.temp / f"output{index}"
            step_output.touch()
            result = subprocess.run(
                [shutil.which("bash"), "--noprofile", "--norc", "-eo", "pipefail", str(script)],
                cwd=self.root, stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True,
                env={**os.environ, "GITHUB_ACTIONS": "true", "RUNNER_TEMP": str(self.temp),
                     "GITHUB_OUTPUT": str(step_output),
                     **{name: expand(value) for name, value in step.get("env", {}).items()}})
            output += result.stdout
            succeeded = succeeded and result.returncode == 0
            if "id" in step:
                for line in step_output.read_text(encoding="utf-8").splitlines():
                    name, value = line.split("=", 1)
                    values[f"steps.{step['id']}.outputs.{name}"] = value
        return succeeded, output

    def test_clean_build_succeeds(self):
        succeeded, output = self.run_action(self.build(0))
        self.assertTrue(succeeded, output)
        self.assertNotIn("::error", output)

    def test_failed_build_still_annotates_changed_lines_and_fails(self):
        succeeded, output = self.run_action(
            self.build(1, ("error", 2, "AI006"), ("warning", 2, "AI007")), fail_on="error")
        self.assertFalse(succeeded)
        self.assertIn("::error file=Example.cs,line=2,col=3,title=AI006", output)
        self.assertIn("::warning file=Example.cs,line=2,col=3,title=AI007", output)
        self.assertIn("The build failed with exit code 1", output)

    def test_failed_build_without_diagnostics_fails_even_with_fail_false(self):
        succeeded, output = self.run_action(self.build(3), fail="false")
        self.assertFalse(succeeded)
        self.assertIn("The build failed with exit code 3", output)

    def test_compile_errors_are_annotated(self):
        for rule in ("CS1002", "xUnit2014"):
            with self.subTest(rule=rule):
                succeeded, output = self.run_action(self.build(1, ("error", 1, rule)))
                self.assertFalse(succeeded)
                self.assertIn(f"::error file=Example.cs,line=1,col=3,title={rule}", output)

    def test_warning_on_changed_line_fails_a_successful_build(self):
        succeeded, output = self.run_action(self.build(0, ("warning", 2, "AI006")))
        self.assertFalse(succeeded)
        self.assertNotIn("The build failed", output)

    def test_fail_on_error_accepts_warnings(self):
        succeeded, output = self.run_action(self.build(0, ("warning", 2, "AI006")), fail_on="error")
        self.assertTrue(succeeded, output)
        self.assertIn("::warning file=Example.cs", output)

    def test_annotate_error_hides_warning_annotations(self):
        succeeded, output = self.run_action(
            self.build(0, ("warning", 2, "AI006")), fail_on="error", annotate="error")
        self.assertTrue(succeeded, output)
        self.assertNotIn("::warning", output)
        self.assertIn("1 diagnostic(s)", output)

    def test_every_line_of_the_build_command_is_checked(self):
        succeeded, output = self.run_action("false\necho not reached")
        self.assertFalse(succeeded)
        self.assertNotIn("not reached", output)

    def test_setup_dotnet_annotations_stop_before_the_build(self):
        _, output = self.run_action("echo building")
        self.assertLess(output.index("::remove-matcher owner=csc::"), output.index("building"))


if __name__ == "__main__":
    unittest.main()

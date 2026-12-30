#!/usr/bin/env python3
"""Report analyzer warnings only on lines changed since a base commit.

Reads build output (MSBuild "file(line,col): warning ID: message" lines) and keeps the warnings
whose line was added or changed in `git diff <base>...HEAD`. Prints them, writes GitHub Actions
annotations when running in Actions, and exits with 1 when the failure threshold is met.

Usage:
  dotnet build 2>&1 | tee build.log
  python3 ritsu_diff.py --base origin/main --log build.log
"""
import argparse
import os
import re
import subprocess
import sys

DEFAULT_PREFIXES = "TIME,AI,ASYNC,DB,DOC,PERF,UNITY,HC,API,CFG,LINQ,STYLE,TEST"
WARNING = re.compile(
    r"^\s*(?P<file>[^\s(][^(]*?)\((?P<line>\d+),(?P<col>\d+)(?:,\d+,\d+)?\):\s*"
    r"(?P<level>warning|error)\s+(?P<id>[A-Za-z]+\d+):\s*(?P<message>.*?)(?:\s+\[[^\]]*\])?\s*$"
)
HUNK = re.compile(r"^@@ -\d+(?:,\d+)? \+(?P<start>\d+)(?:,(?P<count>\d+))? @@")


def git(*args):
    return subprocess.run(["git", *args], check=True, capture_output=True, text=True).stdout


def changed_lines(base):
    """{relative path: set of line numbers added or changed on the HEAD side}."""
    result = {}
    current = None
    # core.quotepath=off keeps non-ASCII names readable; names with spaces end with a tab.
    for line in git("-c", "core.quotepath=off", "diff", "--unified=0", "--no-color", f"{base}...HEAD").splitlines():
        if line.startswith("+++ "):
            path = line[4:].rstrip("\t")
            if len(path) >= 2 and path[0] == '"' and path[-1] == '"':
                path = path[1:-1].replace('\\"', '"').replace("\\\\", "\\")
            current = None if path == "/dev/null" else path[2:] if path.startswith("b/") else path
            if current is not None:
                result.setdefault(current, set())
        elif current is not None:
            m = HUNK.match(line)
            if m:
                start = int(m.group("start"))
                count = int(m.group("count") or "1")
                result[current].update(range(start, start + count))
    return result


def relative(path, root):
    path = path.replace("\\", "/")
    root = root.replace("\\", "/").rstrip("/") + "/"
    if os.path.isabs(path) or re.match(r"^[A-Za-z]:/", path):
        if path.lower().startswith(root.lower()):
            return path[len(root):]
    return path


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--base", required=True, help="base commit or branch, for example origin/main")
    parser.add_argument("--log", required=True, help="build output to read ('-' for stdin)")
    parser.add_argument("--prefixes", default=DEFAULT_PREFIXES,
                        help=f"diagnostic ID prefixes to check, comma separated (default: {DEFAULT_PREFIXES}); '*' for all")
    parser.add_argument("--fail-on", choices=("warning", "error"), default="warning",
                        help="minimum severity that fails the check (default: warning)")
    parser.add_argument("--annotate", choices=("warning", "error"), default="warning",
                        help="minimum severity to annotate in GitHub Actions (default: warning)")
    parser.add_argument("--annotate-build-errors", action="store_true",
                        help="also annotate every other error in the log, on any line and with any ID; "
                             "these do not change the exit code")
    parser.add_argument("--no-fail", action="store_true", help="always exit with 0")
    args = parser.parse_args()

    root = git("rev-parse", "--show-toplevel").strip()
    resolved_root = os.path.realpath(root)
    changed = changed_lines(args.base)
    prefixes = None if args.prefixes == "*" else tuple(p.strip() for p in args.prefixes.split(",") if p.strip())

    text = sys.stdin.read() if args.log == "-" else open(args.log, encoding="utf-8", errors="replace").read()
    seen = set()
    found = []
    build_errors = []
    for raw in text.splitlines():
        m = WARNING.match(raw)
        if not m:
            continue
        diag_id = m.group("id")
        level = m.group("level")
        checked = prefixes is None or re.match(r"^(%s)\d+$" % "|".join(map(re.escape, prefixes)), diag_id)
        if not checked and not (args.annotate_build_errors and level == "error"):
            continue
        source = m.group("file").strip()
        path = relative(source, root)
        # Git may expand a symlinked checkout or a Windows short temp path.
        if path not in changed and os.path.isabs(source):
            path = relative(os.path.realpath(source), resolved_root)
        line = int(m.group("line"))
        on_changed_line = checked and line in changed.get(path, ())
        if not on_changed_line and not (args.annotate_build_errors and level == "error"):
            continue
        key = (path, line, m.group("col"), diag_id, level)
        if key in seen:   # MSBuild prints each warning twice (during the build and in the summary)
            continue
        seen.add(key)
        message = re.sub(r"\s*\(https?://[^)]*\)$", "", m.group("message"))   # drop the help link
        (found if on_changed_line else build_errors).append(
            (path, line, int(m.group("col")), diag_id, message, level))

    in_actions = os.environ.get("GITHUB_ACTIONS") == "true"
    for path, line, col, diag_id, message, level in found + build_errors:
        print(f"{path}({line},{col}): {diag_id}: {message}")
        if in_actions and (args.annotate == "warning" or level == "error"):
            escaped = message.replace("%", "%25").replace("\r", "%0D").replace("\n", "%0A")
            print(f"::{level} file={path},line={line},col={col},title={diag_id}::{escaped}")

    print(f"{len(found)} diagnostic(s) on changed lines (base: {args.base}).")
    if build_errors:
        print(f"{len(build_errors)} other build error(s).")
    should_fail = any(args.fail_on == "warning" or item[5] == "error" for item in found)
    return 1 if should_fail and not args.no_fail else 0


if __name__ == "__main__":
    sys.exit(main())

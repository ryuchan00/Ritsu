"""Compare two runs against identical source snapshots. No third-party dependencies."""
import json
import os
from pathlib import Path
import sys


def compare(before, after, labels):
    rows = ["## Ritsu · OSS comparison", "",
            "| Project | Files | Diagnostics | Added | Removed | Median ms | Allocated MiB |",
            "|---|---:|---:|---:|---:|---:|---:|"]
    changes, warnings, findings = [], {}, set()
    if set(before) != set(after) or not after:
        raise ValueError("Corpus mismatch")
    for name, current in after.items():
        old = before[name]
        if current["files"] != old["files"]:
            raise ValueError("File count mismatch")
        new_ids, old_ids = set(current["findings"]), set(old["findings"])
        findings.update(new_ids)
        added, removed = new_ids - old_ids, old_ids - new_ids
        changes.extend(f"+ {key}" for key in sorted(added))
        changes.extend(f"- {key}" for key in sorted(removed))
        values = []
        for metric, limit, scale in [("Ms", 0.25, 1), ("Bytes", 0.10, 1024**2)]:
            start, end = old["stats"][metric], current["stats"][metric]
            delta = end / start - 1
            values.append(f"{start/scale:.2f} → {end/scale:.2f} ({delta:+.1%})")
            if delta > limit:
                warnings[f"{name} {metric}"] = delta
        rows.append(f"| {name} | {current['files']} | {current['stats']['Count']} | "
                    f"{len(added)} | {len(removed)} | {' | '.join(values)} |")

    lines = set()
    for item in findings:
        file, line, _, rule = item.rsplit(":", 3)
        lines.add(f"{file}:{line}:{rule}")
    missing = labels["required"].keys() - findings
    unexpected = labels["quiet"].keys() & lines
    noise = labels["noise"].keys() & findings
    errors = [f"Missing: {key}" for key in sorted(missing)]
    errors.extend(f"Unexpected: {key}" for key in sorted(unexpected))
    rows += ["", f"Reviewed positives missed: {len(missing)}/{len(labels['required'])}. "
             f"Negative cases flagged: {len(unexpected)}/{len(labels['quiet'])}. "
             f"Context-dependent warnings still present: {len(noise)}/{len(labels['noise'])}.",
             "", "Changes require review. Counts alone do not measure accuracy.",
             "", *[f"- {msg}" for msg in errors],
             "", "~~~diff", *(changes[:40] or ["No changes"]), "~~~"]
    return "\n".join(rows), changes, errors, warnings


def confirmed(first, second):
    # Only mark regressions that clear the threshold in both orders.
    return [f"{key} {first[key]:+.1%} / {second[key]:+.1%}"
            for key in first if key in second]


def read(path):
    return {item["project"]: item for item in json.loads(path.read_text())}


if __name__ == "__main__":
    folder = Path(sys.argv[1])
    review = json.loads(Path(__file__).with_name("review.json").read_text())
    before, after = read(folder / "base.json"), read(folder / "head.json")
    repeats = read(folder / "base-repeat.json"), read(folder / "head-repeat.json")
    for group, repeat in zip((before, after), repeats):
        if group.keys() != repeat.keys() or any(
                row["findings"] != repeat[name]["findings"] for name, row in group.items()):
            raise ValueError("Diagnostic locations changed between repeated runs")
    report, changes, errors, first = compare(before, after, review)
    second = compare(*repeats, review)[3]
    warnings = confirmed(first, second)
    report += "\n\nReverse-order check (advisory only)\n\n"
    report += "\n".join(f"- {msg}" for msg in warnings) or "No repeatable regressions."
    (folder / "changes.diff").write_text("\n".join(changes) + "\n")
    (folder / "summary.md").write_text(report + "\n")
    print(report)
    if os.getenv("GITHUB_STEP_SUMMARY"):
        with open(os.environ["GITHUB_STEP_SUMMARY"], "a") as summary:
            print(report, file=summary)
        for message in warnings:
            print(f"::warning::{message}")
    sys.exit(bool(errors))

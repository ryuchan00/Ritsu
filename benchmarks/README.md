# Measuring Ritsu

CI runs the quality job on PRs, pushes to main, manual dispatch and Sundays
at 06:17 JST. Run it locally on Linux with .NET 8, Bash, Git, Python 3,
curl and unzip. From a clean repository root, choose a baseline commit.

```sh
python3 -m unittest discover -s benchmarks/quality
bash benchmarks/quality/run.sh HEAD^
```

The default baseline is HEAD's first parent (base of the GitHub PR merge
commit, previous commit on main). For a multi-commit push, this covers only
the final commit. Use a specific SHA for longer comparisons. The candidate
uses the working tree. The job never updates a baseline automatically.

## Reading the ritsu-quality artifact

Download the artifact from the CI run within 30 days. Local runs write
`quality-results/` instead.

* `summary.md` compares both analyzers on the same pinned OSS inputs.
  `changes.diff` contains all diagnostic locations added or removed.
  `revisions.txt` records the commits. The four JSON files retain raw
  medians and location lists for both run orders.
* `ritsu.html` and `ritsu.csv` rank analyzers on Ritsu's own sources.
  `OwnMilliseconds` is the time a rule adds to a run with an analyzer that
  does nothing, on one thread; use it to find slow rules. Differences of 1-2 ms are noise.
  The other columns are standalone runs, where shared Roslyn costs recur in
  each row. Use ALL for total cost.
* `perf001.txt` covers [conditional logging](Perf001/README.md) at three sizes.

The driver parses the sources again for each run, outside the measured time,
because rules may cache results per syntax tree. Each
measurement takes the median of 11 runs after 3 warmups. Bytes reflect
process-wide allocations, not peak memory. Time above +25% or allocations
above +10% on the same project in both orders (base/head and head/base)
trigger a warning. Treat these as investigation thresholds. Rerun before
attributing a change to code. A one-off fluctuation does not fail CI.

## Reviewing diagnostics

The runner downloads only pinned archives and extracts library C# sources.
It never builds the upstream projects or runs their scripts. It constructs
Roslyn compilations with .NET 8 runtime references and the projects' feature
symbols. This is a source-level evaluation, not a build for every supported
target framework. See [Dapper](https://github.com/DapperLib/Dapper/tree/2a837ad7d036671ac9a75c9945bb970aa41b7de9/Dapper)
and [Sprache](https://github.com/sprache/Sprache/tree/9d1721bb0dea638e35b9bbb2334fea6f99bf778e/src/Sprache).

[review.json](quality/review.json) records specific expectations and reasons.
Lines and columns are one-based. Missing required diagnostics and unexpected
diagnostics on quiet lines fail the job. The noise list tracks intentional
patterns that match a rule but may be unhelpful. Unreviewed findings have no
assigned truth value. These small samples cannot estimate an overall false
positive rate. When changing pins, review locations and feature symbols
together. For a confirmed false alarm add a focused analyzer test and a
quiet expectation once fixed. Never clear expectations just to pass CI.

## Maintenance cadence (Japan time)

The private Codex Cloud task runs at 08:30. CI failures and open maintenance
PRs come first. Monday collects papers with primary links, evidence and a
testable proposal. Wednesday considers one supported rule. Friday checks
throughput and allocations. Sunday reviews the CI artifact, changed diagnostics
and outstanding issues. Other days focus on reproducible bugs. No change is
required when evidence is insufficient. Research findings stay in the task
history. The task cannot change the workflow, dependencies or review labels.

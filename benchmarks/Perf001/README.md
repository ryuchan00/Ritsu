# PERF001 benchmark

Run from the repository root with the .NET 8 SDK.

```sh
DOTNET_TieredCompilation=0 dotnet run -c Release --project benchmarks/Perf001
```

Each case reuses a compilation with one method containing 1, 100 or 500 distinct
locals, each passed once to a conditional logger. Each iteration creates a new
analyzer driver and checks the diagnostic count and IDs. The harness reports
the median of 11 runs after three warmups. Allocations cover the whole process
during analysis and do not measure peak live memory. For comparisons, copy
this benchmark into both checkouts and run them sequentially on the same host.

One optimization to evaluate is an [inverted index](https://www.khoury.northeastern.edu/home/vip/teach/IRcourse/2_indexing_ngrams/lecture_notes/zobel_inverted_files.pdf)
to group identifier occurrences by name within a syntax scope. Roslyn still
resolves the matching names to distinguish locals from fields. For a scope
with N syntax nodes, I identifiers and K candidate arguments, this replaces
K full walks with one expected O(N) build and O(K + matches) expected lookup
work, excluding semantic binding. The index costs O(I) additional space.
Nested scopes may index overlapping regions. A single candidate in a large
scope may pay for an index that is never reused.

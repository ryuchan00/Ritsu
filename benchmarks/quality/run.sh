#!/usr/bin/env bash
# Run from the repository root. The first parent of a PR merge commit is its base.
set -euo pipefail
export DOTNET_TieredCompilation=0
base=$(git rev-parse --verify "${1:-HEAD^}^{commit}")
out=$(mktemp -d)
trap 'rm -rf -- "$out"' EXIT
mkdir -p "$out/base" "$out/src" quality-results
git archive "$base" src/Ritsu.Analyzers global.json | tar -x -C "$out/base"
printf 'base=%s\nhead=%s\n' "$base" "$(git rev-parse HEAD)" > quality-results/revisions.txt

fetch_sources() {
    local repo=$1 sha=$2 folder=$3 name=${1##*/}
    echo "$repo=$sha" >> quality-results/revisions.txt
    curl -fsSL --retry 3 --max-time 90 "https://codeload.github.com/$repo/zip/$sha" -o "$out/$name.zip"
    unzip -q "$out/$name.zip" "$name-$sha/$folder/*.cs" -d "$out"
    mv "$out/$name-$sha/$folder" "$out/src/$name"
}
fetch_sources DapperLib/Dapper 2a837ad7d036671ac9a75c9945bb970aa41b7de9 Dapper
fetch_sources sprache/Sprache 9d1721bb0dea638e35b9bbb2334fea6f99bf778e src/Sprache

dotnet build "$out/base/src/Ritsu.Analyzers" -c Release
dotnet build benchmarks/AllRules -c Release
runner="$PWD/benchmarks/AllRules/bin/Release/net8.0/AllRules.dll"
dll=src/Ritsu.Analyzers/bin/Release/netstandard2.0/Ritsu.Analyzers.dll
dotnet "$runner" --oss "$out/src" "$out/base/$dll" quality-results/base.json
dotnet "$runner" --oss "$out/src" "$PWD/$dll" quality-results/head.json
# Repeat in reverse order to check sensitivity to host load and warm caches.
dotnet "$runner" --oss "$out/src" "$PWD/$dll" quality-results/head-repeat.json
dotnet "$runner" --oss "$out/src" "$out/base/$dll" quality-results/base-repeat.json
(cd quality-results && dotnet "$runner")
dotnet run -c Release --project benchmarks/Perf001 | tee quality-results/perf001.txt
python3 benchmarks/quality/compare.py quality-results

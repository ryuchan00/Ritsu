#!/usr/bin/env bash
# Prepares a release commit and tag: bumps <Version>, moves the Unshipped rules to a Shipped section,
# updates the version pinned in both READMEs, runs the tests, then commits and tags.
# Pushing the tag starts .github/workflows/release.yml, which publishes to nuget.org.
#
# Usage: scripts/release.sh <version> [--push] [--skip-tests]
#   scripts/release.sh 0.11.0          prepare the commit and tag locally, print the push commands
#   scripts/release.sh 0.11.0 --push   also push main and the tag
set -euo pipefail

cd "$(dirname "$0")/.."

csproj=src/Ritsu.Analyzers/Ritsu.Analyzers.csproj
unshipped=src/Ritsu.Analyzers/AnalyzerReleases.Unshipped.md
shipped=src/Ritsu.Analyzers/AnalyzerReleases.Shipped.md
readmes=(README.md README.ja.md)

die() { echo "release: $*" >&2; exit 1; }

version=""
push=false
run_tests=true
for arg in "$@"; do
  case "$arg" in
    --push) push=true ;;
    --skip-tests) run_tests=false ;;
    -*) die "unknown option $arg" ;;
    *) [ -z "$version" ] || die "more than one version given"; version="$arg" ;;
  esac
done
[ -n "$version" ] || die "usage: scripts/release.sh <version> [--push] [--skip-tests]"
[[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || die "version must look like 1.2.3, got $version"

current=$(sed -n 's|.*<Version>\(.*\)</Version>.*|\1|p' "$csproj")
[ -n "$current" ] || die "no <Version> in $csproj"
[ "$current" != "$version" ] || die "$csproj is already $version"
# Compare as numbers, part by part; sort -V is not in every sort.
IFS=. read -r c1 c2 c3 <<<"$current"
IFS=. read -r v1 v2 v3 <<<"$version"
if (( v1 < c1 || (v1 == c1 && (v2 < c2 || (v2 == c2 && v3 < c3))) )); then
  die "$version is older than the current $current"
fi

[ "$(git branch --show-current)" = main ] || die "run it on main"
{ git diff --quiet && git diff --cached --quiet; } || die "commit or stash the tracked changes first"
git fetch -q origin main
[ "$(git rev-parse HEAD)" = "$(git rev-parse origin/main)" ] || die "main is not the same as origin/main; pull or push first"
! git rev-parse -q --verify "refs/tags/v$version" >/dev/null || die "tag v$version already exists"

# Read the Unshipped rules before changing any file, so that a failure here leaves the tree untouched.
# The "d;" before "}" is for BSD (macOS) sed, which accepts only ";" or a newline after d.
rules=$(sed '1{/^;/d;}' "$unshipped" | sed '/./,$!d')

# perl -pi, not sed -i: GNU and BSD (macOS) sed take different -i arguments.
# <Version>
perl -pi -e "s|<Version>\Q$current\E</Version>|<Version>$version</Version>|" "$csproj"

# Only the pinned install lines, so that other numbers in the READMEs stay as they are.
for readme in "${readmes[@]}"; do
  perl -pi \
    -e "s|--version \Q$current\E\b|--version $version|g;" \
    -e "s|Version=\"\Q$current\E\"|Version=\"$version\"|g;" \
    -e "s|diff-action\@v\Q$current\E\b|diff-action\@v$version|g;" \
    "$readme"
  grep -q "$version" "$readme" || die "$readme has no pinned version $current to update"
done

# Unshipped rules become a Shipped section. A release without new rules adds no section.
if [ -n "$rules" ]; then
  printf '\n## Release %s\n\n%s\n' "$version" "$rules" >> "$shipped"
  head -1 "$unshipped" > "$unshipped.tmp" && mv "$unshipped.tmp" "$unshipped"
  echo "release: moved to Shipped:"
  grep -E '^[A-Z]+[0-9]+ \|' <<<"$rules" | sed 's/^/  /'
else
  echo "release: no new rules in $unshipped"
fi

if $run_tests; then
  dotnet test --configuration Release
fi

git add "$csproj" "$unshipped" "$shipped" "${readmes[@]}"
git commit -q -m "chore: release $version"
git tag "v$version"
echo "release: committed $(git rev-parse --short HEAD) and tagged v$version"

if $push; then
  git push origin main
  git push origin "v$version"
  echo "release: pushed; watch it with: gh run list --workflow release.yml --limit 1"
else
  echo "release: push it with:"
  echo "  git push origin main && git push origin v$version"
  echo "release: or undo it with:"
  echo "  git tag -d v$version && git reset --hard HEAD~1"
fi

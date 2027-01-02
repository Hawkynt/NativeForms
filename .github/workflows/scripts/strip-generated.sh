#!/usr/bin/env bash
#
# Drops a branch's changes to the generated files (.github/generated-files.txt): resets each one to
# the base's version and commits that, so the pull request no longer conflicts on them. Generated
# files are main-only; generate.yml regenerates them after the landing.
#
#   strip-generated.sh <base> [--no-commit]
#
#   <base>         the branch the pull request targets, usually origin/main (fetch it first)
#   --no-commit    stage the reset and leave committing to you
#
# A package README is reset only inside its API:BEGIN ... API:END block; its hand-written text stays.
# A generated file the base does not have is kept: it cannot conflict, and a new gallery page's picture
# would otherwise be missing until the next refresh. Run it on a clean checkout of the branch; it
# commits with your own identity and signing, then push as usual (a rebased branch: --force-with-lease).
set -euo pipefail

usage() { echo "usage: $0 <base> [--no-commit]" >&2; exit 2; }
[ $# -ge 1 ] && [ $# -le 2 ] || usage
base=$1
commit=1
if [ $# -eq 2 ]; then
  [ "$2" = --no-commit ] || usage
  commit=
fi

here=$(cd "$(dirname "$0")" && pwd)
root=$(git rev-parse --show-toplevel)
cd "$root"
git rev-parse --verify -q "$base^{commit}" > /dev/null || { echo "$base is no commit (fetch it first?)" >&2; exit 2; }
if [ -n "$(git status --porcelain --untracked-files=no)" ]; then
  echo "the working tree has changes; commit or stash them first" >&2
  exit 1
fi

mapfile -t on_base < <("$here/generated-files.sh" "$base")
mapfile -t on_head < <("$here/generated-files.sh" HEAD)
declare -A in_base=()
for file in "${on_base[@]}"; do in_base[$file]=1; done

begin='<!-- API:BEGIN'
end='<!-- API:END -->'
# Prints $2 (the branch's text) with its API block replaced by the one in $1 (the base's text).
splice() {
  awk -v begin="$begin" -v end="$end" '
    FNR == NR { if (index($0, begin) == 1) inside = 1; if (inside) block = block $0 "\n"; if (index($0, end) == 1) inside = 0; next }
    index($0, begin) == 1 { printf "%s", block; skipping = 1; next }
    skipping { if (index($0, end) == 1) skipping = 0; next }
    { print }' "$1" "$2"
}

whole=()
spliced=()
scratch=$(mktemp -d "${TMPDIR:-$(git rev-parse --absolute-git-dir)}/strip-generated.XXXXXX")
trap 'rm -rf "$scratch"' EXIT
for file in "${on_base[@]}"; do
  if [[ "$file" == */README.md ]] && git cat-file -e "HEAD:$file" 2> /dev/null; then
    git show "$base:$file" > "$scratch/base"
    git show "HEAD:$file" > "$scratch/head"
    if grep -q "^$begin" "$scratch/base" && grep -q "^$end" "$scratch/base" \
      && grep -q "^$begin" "$scratch/head" && grep -q "^$end" "$scratch/head"; then
      splice "$scratch/base" "$scratch/head" > "$file"
      spliced+=("$file")
      continue
    fi
  fi
  whole+=("$file")
done
[ ${#whole[@]} -eq 0 ] || git checkout "$base" -- "${whole[@]}"
[ ${#spliced[@]} -eq 0 ] || git add -- "${spliced[@]}"

for file in "${on_head[@]}"; do
  [ -n "${in_base[$file]-}" ] || echo "kept, new on this branch: $file"
done

if git diff --cached --quiet; then
  echo "no generated file differs from $base"
  exit 0
fi
git diff --cached --stat
if [ -n "$commit" ]; then
  git commit -q -m '- generated-file changes; main regenerates them (strip-generated.sh)'
  echo "committed $(git rev-parse --short HEAD); push the branch"
fi

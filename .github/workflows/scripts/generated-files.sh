#!/usr/bin/env bash
#
# Prints the generated files that .github/generated-files.txt names, one repository-relative path per
# line, sorted. The list is always read from the working tree.
#
#   generated-files.sh          the files of the working tree: tracked, or new and not ignored
#   generated-files.sh <rev>    the files of that commit's tree
#
# Each line of the list is a git glob (`:(glob)`, so `*` stays within one path segment); a line
# starting with `!` excludes (`:(glob,exclude)`). generate.yml commits these files on main, and
# strip-generated.sh resets them on a pull-request branch.
set -euo pipefail

root=$(git rev-parse --show-toplevel)
cd "$root"
list=.github/generated-files.txt
[ -f "$list" ] || { echo "$list is missing" >&2; exit 2; }

specs=()
while IFS= read -r line || [ -n "$line" ]; do
  line="${line%$'\r'}"
  line="${line#"${line%%[![:space:]]*}"}"
  line="${line%"${line##*[![:space:]]}"}"
  case "$line" in
    '' | '#'*) ;;
    '!'*) specs+=(":(glob,exclude)${line#!}") ;;
    *) specs+=(":(glob)$line") ;;
  esac
done < "$list"
[ ${#specs[@]} -gt 0 ] || { echo "$list names no files" >&2; exit 2; }

if [ $# -eq 0 ]; then
  git ls-files -z --cached --others --exclude-standard -- "${specs[@]}" \
    | while IFS= read -r -d '' path; do [ -e "$path" ] && printf '%s\n' "$path"; done | sort -u
else
  rev=$(git rev-parse --verify -q "$1^{commit}") || { echo "$1 is no commit" >&2; exit 2; }
  # ls-tree takes no pathspec magic; a throwaway index of that tree lets ls-files match the same globs.
  index=$(git rev-parse --git-path generated-files.index)
  trap 'rm -f "$index"' EXIT
  GIT_INDEX_FILE="$index" git read-tree "$rev"
  GIT_INDEX_FILE="$index" git ls-files -z -- "${specs[@]}" | tr '\0' '\n' | sort -u
fi

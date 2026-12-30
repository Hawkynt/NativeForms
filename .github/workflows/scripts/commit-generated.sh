#!/usr/bin/env bash
#
# Commits every regenerated file that changed as ONE signed commit (#584) onto `generated/refresh`,
# with a pull request, when run on the default branch. Generated files are main-only
# (.github/generated-files.txt): on any other branch this commits nothing.
#
# The same contract as RepositoryTemplate's commit-generated-file action, which this replaces only
# because that one makes a commit per file:
#
#   - The commit is made through the Git Database API with the workflow token, so GitHub signs it; an
#     unsigned commit would make the branch unmergeable (required_signatures). A commit GitHub did not
#     sign is never put on a branch: the script stops instead.
#   - A workflow-token commit starts no workflow, so the new head gets no gate run of its own. After
#     committing, the script dispatches DISPATCH (smoke.yml, or ci.yml when there is none) on the branch.
#   - Never onto a working branch or merge-train, and never onto the default branch itself.
#
#   FILES     repository-relative paths and globs, separated by blanks
#   MESSAGE   commit message, house style (+ - * # !)
#   DISPATCH  workflow dispatched after a commit; empty for none
set -euo pipefail

: "${FILES:?FILES is required}"
: "${MESSAGE:?MESSAGE is required}"
: "${GITHUB_REPOSITORY:?}"
: "${GITHUB_REF_NAME:?}"
: "${GH_TOKEN:?GH_TOKEN is required}"
DISPATCH="${DISPATCH-smoke.yml}"
repo=$GITHUB_REPOSITORY

branch="${GITHUB_HEAD_REF:-$GITHUB_REF_NAME}"
default_branch=$(gh api "repos/$repo" --jq '.default_branch')
if [ "$branch" != "$default_branch" ]; then
  echo "::notice::not committing onto $branch: generated files are main-only; $default_branch is refreshed after each landing."
  exit 0
fi
refresh=generated/refresh
: "${GITHUB_SHA:?}"
if ! gh api "repos/$repo/git/ref/heads/$refresh" --silent 2>/dev/null; then
  gh api -X POST "repos/$repo/git/refs" -f ref="refs/heads/$refresh" -f sha="$GITHUB_SHA" --silent || true
elif [ "$(gh api "repos/$repo/compare/$refresh...$GITHUB_SHA" --jq .ahead_by)" != 0 ]; then
  gh api -X PATCH "repos/$repo/git/refs/heads/$refresh" -f sha="$GITHUB_SHA" -F force=true --silent
fi
branch=$refresh

# Split FILES on blanks without globbing, then glob each pattern without splitting what it matches.
read -r -a patterns <<< "$FILES"
shopt -s nullglob
files=()
for pattern in "${patterns[@]}"; do
  IFS=
  matches=($pattern)
  IFS=$' \t\n'
  if [ ${#matches[@]} -eq 0 ]; then
    echo "::error::$pattern does not exist — the step that generates it produced nothing."
    exit 1
  fi
  files+=("${matches[@]}")
done
shopt -u nullglob

# One attempt: compare each file with the branch head, upload the changed ones, commit them on top of
# that head and move the branch there. Returns 2 when the branch moved in between.
attempt() {
  local head tree listing entries=() file local_sha blob mode commit verified
  # Called in a condition, so errexit is off in here: every call that can fail says so itself.
  head=$(gh api "repos/$repo/git/ref/heads/$branch" --jq '.object.sha') || return 1
  tree=$(gh api "repos/$repo/git/commits/$head" --jq '.tree.sha') || return 1
  listing=$(gh api "repos/$repo/git/trees/$tree?recursive=1") || return 1
  if [ "$(jq -r '.truncated' <<< "$listing")" = true ]; then
    echo "::error::the tree of $branch is too large to list in one call."
    return 1
  fi
  declare -A remote=()
  while IFS=$'\t' read -r sha path; do
    remote[$path]=$sha
  done < <(jq -r '.tree[] | select(.type == "blob") | "\(.sha)\t\(.path)"' <<< "$listing")

  for file in "${files[@]}"; do
    local_sha=$(git hash-object -- "$file") || return 1
    if [ "${remote[$file]-}" = "$local_sha" ]; then
      continue
    fi
    blob=$(base64 -w0 -- "$file" | jq -Rs '{content: ., encoding: "base64"}' \
      | gh api -X POST "repos/$repo/git/blobs" --input - --jq '.sha') || return 1
    mode=100644
    [ -x "$file" ] && mode=100755
    entries+=("$(jq -nc --arg path "$file" --arg sha "$blob" --arg mode "$mode" '{path: $path, mode: $mode, type: "blob", sha: $sha}')")
    echo "changed: $file"
  done
  if [ ${#entries[@]} -eq 0 ]; then
    echo "::notice::every generated file is already on $branch as regenerated — nothing to commit."
    return 3
  fi

  tree=$(printf '%s\n' "${entries[@]}" | jq -s --arg base "$tree" '{base_tree: $base, tree: .}' \
    | gh api -X POST "repos/$repo/git/trees" --input - --jq '.sha') || return 1
  read -r commit verified < <(jq -n --arg message "$MESSAGE" --arg tree "$tree" --arg parent "$head" \
      '{message: $message, tree: $tree, parents: [$parent]}' \
    | gh api -X POST "repos/$repo/git/commits" --input - --jq '"\(.sha) \(.verification.verified)"')
  if [ "$verified" != true ]; then
    echo "::error::GitHub did not sign commit $commit; leaving $branch as it is."
    return 1
  fi
  if ! gh api -X PATCH "repos/$repo/git/refs/heads/$branch" -f sha="$commit" -F force=false --silent; then
    return 2
  fi
  echo "committed ${commit:0:8} (${#entries[@]} file(s)) to $branch, verified=$verified"
}

status=2
for _ in 1 2 3; do
  status=0
  attempt || status=$?
  [ "$status" = 2 ] || break
  echo "::notice::$branch moved while committing; trying again on its new head."
done
case "$status" in
  0) ;;
  3) exit 0 ;;
  *) exit 1 ;;
esac

if [ "$(gh api "repos/$repo/pulls?head=${repo%%/*}:$refresh&state=open" --jq length)" = 0 ]; then
  gh api -X POST "repos/$repo/labels" -f name=generated -f color=ededed --silent 2>/dev/null || true
  number=$(gh api -X POST "repos/$repo/pulls" -f title='* refresh generated documents and images' \
    -f head="$refresh" -f base="$default_branch" \
    -f body='* regenerated after the merge train landed on the default branch' --jq .number) || number=
  if [ -n "$number" ]; then
    gh api -X POST "repos/$repo/issues/$number/labels" -f 'labels[]=generated' --silent
    echo "opened #$number with the refreshed files"
  fi
fi

if [ -n "$DISPATCH" ]; then
  workflow="$DISPATCH"
  if ! gh api "repos/$repo/actions/workflows/$workflow" --silent 2>/dev/null; then
    workflow=ci.yml
  fi
  gh workflow run "$workflow" --repo "$repo" --ref "$branch" \
    && echo "dispatched $workflow on $branch for the new head" \
    || echo "::warning::could not dispatch $workflow on $branch (does the job have actions: write?); the new head has no gate run and cannot board the merge train"
fi

#!/usr/bin/env bash
# Copies regenerated screenshots over the committed ones, but only where the picture really changed:
#   scripts/update-screenshots.sh <new-dir> <docs-dir> [<per-mille>]
# The gallery shows today's date and the time of day (clock faces, pickers, calendars), so two runs
# never produce the same bytes. A picture whose size is unchanged and whose differing pixels stay at or
# below <per-mille> (default 0.5, i.e. 0.05% of the pixels: a moved clock hand or a new date, but not a
# new one-pixel border around a panel) keeps the committed file: otherwise every push
# and every refresh after a landing would commit the clock again, and the refresh would never settle.
# A picture <docs-dir> does not have yet is added when README.md or docs/backends.md links to it: that is how a
# new page gets its first picture. Any other new one (a run takes more than the documentation shows) is named
# and skipped. Run from the repository root.
set -euo pipefail
new=$1
docs=$2
limit=${3:-0.5}

updated=0
for target in "$docs"/*.png; do
  name=$(basename "$target")
  fresh="$new/$name"
  if [ ! -f "$fresh" ]; then
    echo "::warning::$name was not regenerated; the committed picture stays"
    continue
  fi

  if [ "$(magick identify -format %wx%h "$fresh")" = "$(magick identify -format %wx%h "$target")" ]; then
    pixels=$(magick identify -format '%w*%h' "$fresh")
    pixels=$((pixels))
    # AE with a little fuzz: anti-aliasing noise is not a change. compare exits 1 when images differ.
    differing=$(magick compare -metric AE -fuzz 1% "$fresh" "$target" null: 2>&1 >/dev/null | cut -d' ' -f1 || true)
    differing=$(printf '%.0f' "$differing")
    if awk -v d="$differing" -v p="$pixels" -v l="$limit" 'BEGIN { exit !(d * 1000 <= p * l) }'; then
      echo "$name: $differing of $pixels pixels differ, kept"
      continue
    fi
    echo "$name: $differing of $pixels pixels differ, updated"
  else
    echo "$name: size changed, updated"
  fi

  cp "$fresh" "$target"
  updated=$((updated + 1))
done

linked() { # <picture>: a page links to it, by its path from that page's folder
  local page
  for page in README.md docs/backends.md; do
    if [ -f "$page" ] && grep -qF "]($(realpath --relative-to="$(dirname "$page")" "$1"))" "$page"; then
      return 0
    fi
  done
  return 1
}

added=0
for fresh in "$new"/*.png; do
  name=$(basename "$fresh")
  target="$docs/$name"
  if [ ! -f "$fresh" ] || [ -f "$target" ]; then
    continue
  fi
  if ! linked "$target"; then
    echo "$name: new, not linked, skipped"
    continue
  fi

  cp "$fresh" "$target"
  echo "$name: new, added"
  added=$((added + 1))
done

echo "$updated picture(s) updated, $added added in $docs"

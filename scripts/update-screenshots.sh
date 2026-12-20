#!/usr/bin/env bash
# Copies regenerated screenshots over the committed ones, but only where the picture really changed:
#   scripts/update-screenshots.sh <new-dir> <docs-dir> [<per-mille>]
# The gallery shows today's date and the time of day (clock faces, pickers, calendars), so two runs
# never produce the same bytes. A picture whose size is unchanged and whose differing pixels stay at or
# below <per-mille> (default 0.5, i.e. 0.05% of the pixels: a moved clock hand or a new date, but not a
# new one-pixel border around a panel) keeps the committed file: otherwise every push
# and every refresh after a landing would commit the clock again, and the refresh would never settle.
# Only files that already exist in <docs-dir> are considered, so a new page needs its first picture
# committed by hand, together with the text that shows it.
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

echo "$updated picture(s) updated in $docs"

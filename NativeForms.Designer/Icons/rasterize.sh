#!/usr/bin/env bash
# Rasterizes the designer's icon set (icons.txt) to PNG at 16, 20, 24, 32 and 48 px under png/.
#
# Build-machine only: it needs curl, rsvg-convert (librsvg) and ImageMagick 7 (magick). The build
# never runs it; the PNGs it writes are committed, so the designer needs no SVG renderer.
#
#   fluent: Fluent UI System Icons, Regular, at the commit below. Each size uses the SVG drawn for that
#           size when the set has one, else the nearest larger one, else the nearest smaller one. The PNG keeps only the
#           alpha (grey + alpha), as the designer tints it with the theme's text colour.
#   emoji:  Fluent Emoji, Flat style, at the commit below, in full colour.
#
# Usage: Icons/rasterize.sh [work folder for downloads]
set -euo pipefail

FLUENT_COMMIT=e4d15eae757a9b04c9b22186c0b1806f7a7134cc
EMOJI_COMMIT=1ffb34c752ecf5d402f04cfb4b392c77f57c54bc
SIZES=(16 20 24 32 48)

here="$(cd "$(dirname "$0")" && pwd)"
work="${1:-$here/.download}"
out="$here/png"
mkdir -p "$work" "$out"

fetch() { # url file -> 0 when downloaded
  [ -s "$2" ] && return 0
  curl -sfL -o "$2" "$1" || { rm -f "$2"; return 1; }
}

fluent_svg() { # folder size -> path of the SVG to use for that size
  local folder="$1" size="$2" slug candidate file
  slug="$(echo "$folder" | tr '[:upper:]' '[:lower:]' | tr ' ' '_')"
  local order=("$size")
  for candidate in 12 16 20 24 28 32 48; do [ "$candidate" -gt "$size" ] && order+=("$candidate"); done
  for candidate in 48 32 28 24 20 16 12; do [ "$candidate" -lt "$size" ] && order+=("$candidate"); done
  for candidate in "${order[@]}"; do
    file="$work/fluent_${slug}_${candidate}.svg"
    if fetch "https://raw.githubusercontent.com/microsoft/fluentui-system-icons/$FLUENT_COMMIT/assets/${folder// /%20}/SVG/ic_fluent_${slug}_${candidate}_regular.svg" "$file"; then
      echo "$file"
      return 0
    fi
  done
  echo "no SVG for '$folder'" >&2
  return 1
}

emoji_svg() { # folder -> path of its Flat SVG
  local folder="$1" slug file
  slug="$(echo "$folder" | tr '[:upper:]' '[:lower:]' | tr ' ' '_')"
  file="$work/emoji_${slug}.svg"
  fetch "https://raw.githubusercontent.com/microsoft/fluentui-emoji/$EMOJI_COMMIT/assets/${folder// /%20}/Flat/${slug}_flat.svg" "$file" \
    || { echo "no SVG for emoji '$folder'" >&2; return 1; }
  echo "$file"
}

trim() { local s="$1"; s="${s#"${s%%[![:space:]]*}"}"; echo "${s%"${s##*[![:space:]]}"}"; }

while IFS='|' read -r key source folder; do
  case "$key" in \#*) continue ;; esac
  key="$(trim "$key")"
  source="$(trim "${source:-}")"
  folder="$(trim "${folder:-}")"
  [ -z "$key" ] && continue
  for size in "${SIZES[@]}"; do
    png="$out/${key}_${size}.png"
    if [ "$source" = fluent ]; then
      svg="$(fluent_svg "$folder" "$size")"
      rsvg-convert -w "$size" -h "$size" "$svg" -o "$work/tmp.png"
      magick "$work/tmp.png" -alpha extract -background black -alpha shape -strip \
        -define png:color-type=4 -define png:bit-depth=8 "$png"
    else
      svg="$(emoji_svg "$folder")"
      rsvg-convert -w "$size" -h "$size" "$svg" -o "$work/tmp.png"
      magick "$work/tmp.png" -strip -define png:color-type=6 -define png:bit-depth=8 "$png"
    fi
  done
done < "$here/icons.txt"

rm -f "$work/tmp.png"
du -cb "$out"/*.png | tail -1

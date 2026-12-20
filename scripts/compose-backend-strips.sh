#!/usr/bin/env bash
# Builds the side-by-side strips of docs/backends.md from the three gallery shoots (--shoot):
#   scripts/compose-backend-strips.sh <gtk-dir> <win32-dir> <cocoa-dir> <out-dir>
# Each page becomes one PNG, left to right GTK 3, Win32, Cocoa, every panel at its own pixels under a
# caption and padded to a common height. A page any backend did not photograph is left alone, so a
# failed shoot keeps the strip that was there rather than committing a partial one.
set -euo pipefail
gtk=$1
win=$2
mac=$3
out=$4
mkdir -p "$out"

panel() { # <png> <caption> <height> <result>
  magick \( -size "$(magick identify -format %w "$1")x38" xc:'#f4f4f4' -font DejaVu-Sans -pointsize 16 -fill '#222222' \
              -gravity center -annotate +0+0 "$2" \) \
         \( "$1" -background '#f4f4f4' -gravity north -extent "$(magick identify -format %w "$1")x$3" \) \
         -append "$4"
}

made=0
for shot in "$gtk"/[0-9][0-9]-*.png; do
  name=$(basename "$shot")
  if [ ! -f "$win/$name" ] || [ ! -f "$mac/$name" ]; then
    echo "::warning::$name: not photographed on every backend, the strip is kept as it was"
    continue
  fi

  height=0
  for f in "$shot" "$win/$name" "$mac/$name"; do
    h=$(magick identify -format %h "$f")
    [ "$h" -gt "$height" ] && height=$h
  done

  work=$(mktemp -d)
  panel "$shot" "GTK 3 (Linux)" "$height" "$work/1.png"
  panel "$win/$name" "Win32 (Windows)" "$height" "$work/2.png"
  panel "$mac/$name" "Cocoa (macOS)" "$height" "$work/3.png"
  magick "$work/1.png" "$work/2.png" "$work/3.png" -background '#d0d0d0' -splice 2x0 +append -chop 2x0 \
         -bordercolor white -border 4 -alpha off -depth 8 -strip "$out/$name"
  rm -rf "$work"
  made=$((made + 1))
done

echo "composed $made strip(s) into $out"

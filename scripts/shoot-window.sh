#!/usr/bin/env bash
# Photographs the first window titled exactly <title> that <command> opens on the current X display,
# then ends the command: scripts/shoot-window.sh <title> <file.png> -- <command> [args...]
# For apps that cannot photograph themselves; run it under xvfb-run, with xdotool and ImageMagick.
set -euo pipefail
title=$1
out=$2
shift 3
GDK_BACKEND=x11 "$@" &
app=$!
trap 'kill "$app" 2>/dev/null || true' EXIT
id=$(timeout 60 xdotool search --sync --onlyvisible --name "^${title}\$" | head -n1)
# Without a window manager nothing focuses the window; GTK draws an unfocused one in its backdrop state.
xdotool windowfocus --sync "$id"
sleep 3
mkdir -p "$(dirname "$out")"
import -window "$id" "$out"

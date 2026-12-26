#!/usr/bin/env bash
# Run from the repository root. Stage only the selected public media, never the game or saves.
set -euo pipefail
trailer=${1:-out/media/trailer.mp4}
test -s "$trailer"
dest=out/site
mkdir -p "$dest/assets/art"
cp site/{index.html,main.js,style.css} icon.svg "$dest/"
cp -r site/captures "$dest/"
cp "$trailer" "$dest/trailer.mp4"
cp -r assets/{faces,music,loop.ogg} "$dest/assets/"
cp assets/art/{title,hall,roof,pier,still_*_1}.webp "$dest/assets/art/"

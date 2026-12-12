#!/usr/bin/env bash
# Downloads the community BASICODE program collection (about 26 MB, 1000+ programs) into
# examples/basicode/ for manual testing. The files are git-ignored: the collection has no
# licence for redistribution, so only this script is committed.
#
# Source: https://github.com/robhagemans/basicode
#   Basicode-2a/, Chip_Shop_Basicode_2/, Wiegand_Fillinger_Basicode_2/  BASICODE-2 programs (.bc2)
#   Basicode-3/                                                        BASICODE-3 programs (.bc3)
#   Best_of_Basicode_1..7/, Verzamelcassette_1..9/, KC-Club/, ...      broadcast collections
#
# BASICODE-1 (1980) was only the audio transmission format, with no language standard of its own,
# so the collection has no .bc1 sources; the earliest broadcasts are stored in BASICODE-2 form.
set -euo pipefail

root="$(cd "$(dirname "$0")/.." && pwd)"
target="$root/examples/basicode"

rm -rf "$target"
git clone --depth 1 --quiet https://github.com/robhagemans/basicode.git "$target"
rm -rf "$target/.git"

echo "Downloaded $(find "$target" -iname '*.bc2' | wc -l | tr -d ' ') BASICODE-2 and" \
  "$(find "$target" -iname '*.bc3' | wc -l | tr -d ' ') BASICODE-3 programs into $target"

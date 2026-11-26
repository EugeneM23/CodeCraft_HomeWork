#!/usr/bin/env bash
# Copies the pack files the game uses into Assets/Game under our names (Tools/Cleanup/pack-copies.tsv),
# each with its .meta (import settings kept) and a new GUID derived from the destination path, so a re-run
# gives the same GUIDs. Writes Tools/Cleanup/pack-guid-map.tsv (old GUID -> new GUID) for remap-pack-guids.sh.
#
# Usage (Git Bash, from the project root): Tools/Cleanup/copy-pack-assets.sh <packs-root>
#   <packs-root> is the Assets folder that holds the packs, e.g. "/c/!!!Work/CodeCraft_HomeWork_ATOMIC/Assets"
#   (before the move) or the same with /3rdParty after it. A copy that already exists is left as it is.
set -euo pipefail
SRC_ROOT="${1:?packs root (the Assets folder holding the packs)}"
LIST="Tools/Cleanup/pack-copies.tsv"
MAP="Tools/Cleanup/pack-guid-map.tsv"
EXTRA="Tools/Cleanup/pack-guid-redirects.tsv"

: > "$MAP.tmp"
while IFS=$'\t' read -r src dst; do
    [ -z "$src" ] && continue
    from="$SRC_ROOT/$src"
    # After the move the packs sit in Assets/3rdParty/<pack>; the list names them by their old place.
    [ -f "$from" ] || from="$SRC_ROOT/3rdParty/${src#3rdParty/}"
    old=$(grep -m1 '^guid:' "$from.meta" | awk '{print $2}')
    new=$(printf 'cleanup-3rdparty:%s' "$dst" | md5sum | cut -c1-32)
    printf '%s\t%s\t%s\n' "$old" "$new" "$dst" >> "$MAP.tmp"
    if [ ! -f "$dst" ]; then
        mkdir -p "$(dirname "$dst")"
        cp "$from" "$dst"
        sed -E "s/^guid: [0-9a-f]{32}/guid: $new/" "$from.meta" > "$dst.meta"
    fi
done < "$LIST"
[ -f "$EXTRA" ] && grep -v '^#' "$EXTRA" >> "$MAP.tmp" || true
mv "$MAP.tmp" "$MAP"
echo "copied/checked $(wc -l < "$LIST") files; map: $MAP ($(wc -l < "$MAP") GUIDs)"

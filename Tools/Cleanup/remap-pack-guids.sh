#!/usr/bin/env bash
# Re-points every reference in our assets from a pack file to its copy in Assets/Game
# (Tools/Cleanup/pack-guid-map.tsv: old GUID, new GUID, copy path). Safe to run again, e.g. after a branch
# that still references the packs is merged. Then run check-pack-refs.sh.
#
# Usage (Git Bash, from the project root, Unity editor closed): Tools/Cleanup/remap-pack-guids.sh
set -euo pipefail
MAP="Tools/Cleanup/pack-guid-map.tsv"
SED="$(mktemp)"
# Bare GUIDs too: TextMesh Pro font assets keep the source font's GUID in m_SourceFontFileGUID.
awk -F'\t' '{printf "s/%s/%s/g\n", $1, $2}' "$MAP" > "$SED"
olds="$(cut -f1 "$MAP" | paste -sd'|')"
n=0
while IFS= read -r -d '' f; do
    sed -i -f "$SED" "$f"
    n=$((n + 1))
    echo "  $f"
done < <(grep -rlIZE --exclude='*.cs' "($olds)" Assets/Game Assets/Modules Assets/Settings ProjectSettings || true)
rm -f "$SED"
echo "re-pointed $n files"

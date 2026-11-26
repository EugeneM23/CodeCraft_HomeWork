#!/usr/bin/env bash
# Finds references from our assets (Assets/Game, Modules, Settings, Resources, ProjectSettings) to any file of a
# third-party pack: the GUIDs of every .meta under Assets/3rdParty (and of packs still at their old places).
# Prints "our file <- pack file" and exits 1 when there is any. Code paths are checked by grep for the folders.
#
# Usage (Git Bash, from the project root): Tools/Cleanup/check-pack-refs.sh [packs-root ...]
set -uo pipefail
ROOTS=("$@")
[ ${#ROOTS[@]} -eq 0 ] && ROOTS=(Assets/3rdParty Assets/PolygonApocalypse Assets/Synty "Assets/SimplePoly City - Low Poly Assets" "Assets/SCI-FI UI Pack Pro" "Assets/Kawaii_Tanks_Project (Free)")
TMP="$(mktemp -d)"
for r in "${ROOTS[@]}"; do
    [ -d "$r" ] || continue
    find "$r" -name '*.meta' -print0 | xargs -0 grep -H -m1 '^guid:' | sed -E 's#^(.*)\.meta:guid: ([0-9a-f]{32}).*#\2\t\1#'
done | sort > "$TMP/pack.tsv"
for r in Assets/Game Assets/Modules Assets/Settings Assets/Resources ProjectSettings; do
    grep -rIoE --exclude='*.cs' 'guid: ?[0-9a-f]{32}' "$r" | sed -E 's#^(.*):guid: ?([0-9a-f]{32})#\2\t\1#'
done | sort -u > "$TMP/ours.tsv"
awk -F'\t' 'NR==FNR{p[$1]=$2;next} ($1 in p){print $2" <- "p[$1]}' "$TMP/pack.tsv" "$TMP/ours.tsv" | sort -u > "$TMP/hits.txt"
code=$(grep -rnE --include='*.cs' '"Assets/(3rdParty|PolygonApocalypse|Synty|SimplePoly|SCI-FI|Kawaii)' Assets/Game Assets/Modules | grep -v 'Editor/' || true)
echo "pack GUIDs: $(wc -l < "$TMP/pack.tsv"), our references: $(wc -l < "$TMP/ours.tsv"), hits: $(wc -l < "$TMP/hits.txt")"
cat "$TMP/hits.txt"
[ -n "$code" ] && { echo "runtime code paths into packs:"; echo "$code"; }
status=0
[ -s "$TMP/hits.txt" ] && status=1
[ -n "$code" ] && status=1
rm -rf "$TMP"
exit $status

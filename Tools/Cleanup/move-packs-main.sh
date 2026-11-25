#!/usr/bin/env bash
# The last step of the tidy-up, for the MAIN checkout, run with every Unity editor on it closed, right after the
# cleanup branch is merged into game/develop there. The merge already brought every pack into Assets/3rdParty/<Pack>
# (in git, without raw sources). What is left at the old places is the local copy: this script
#   1. moves the raw sources that are not in git (PSD and the like, Assets/3rdParty/.gitignore) to the new place,
#      never overwriting a file the merge brought;
#   2. deletes the old pack folders and their .meta (same GUIDs as the new ones: both must not stay);
#   3. deletes empty folders under Assets and their .meta;
#   4. runs the GUID scan (check-pack-refs.sh).
#
# Usage (Git Bash, from the project root):
#   Tools/Cleanup/move-packs-main.sh            # dry run: prints what it would do
#   Tools/Cleanup/move-packs-main.sh --apply
set -euo pipefail
APPLY="${1:-}"
run() { echo "+ $*"; if [ "$APPLY" = "--apply" ]; then "$@"; fi; }

[ -d Assets/3rdParty ] && [ -d ProjectSettings ] || { echo "run from the project root, after the merge"; exit 1; }
if [ -f Temp/UnityLockfile ] && ! (exec 3>>Temp/UnityLockfile) 2>/dev/null; then echo "a Unity editor has this project open: close it"; exit 1; fi

for p in PolygonApocalypse Synty "SimplePoly City - Low Poly Assets" "Kawaii_Tanks_Project (Free)" "SCI-FI UI Pack Pro"; do
    old="Assets/$p" new="Assets/3rdParty/$p"
    [ -e "$old" ] || { echo "  (no $old)"; continue; }
    [ -d "$new" ] || { echo "  $new is missing: is the cleanup branch merged? $old left as it is"; continue; }
    # 1. Files only the local copy has (raw sources), with their .meta.
    (cd "$old" && find . -type f) | while IFS= read -r f; do
        [ -e "$new/$f" ] && continue
        echo "+ keep $old/${f#./} -> $new/${f#./}"
        if [ "$APPLY" = "--apply" ]; then
            mkdir -p "$(dirname "$new/$f")"
            mv "$old/$f" "$new/$f"
        fi
    done
    # 2. The old copy.
    run rm -rf "$old"
    [ -f "$old.meta" ] && run rm -f "$old.meta"
done

# 3. Empty folders (nothing but .meta files under them), deepest first, with their .meta.
find Assets -depth -type d | while IFS= read -r d; do
    [ -z "$(find "$d" -type f ! -name '*.meta' -print -quit)" ] || continue
    run rm -rf "$d"
    [ -f "$d.meta" ] && run rm -f "$d.meta"
done

# 4. Nothing of ours may point into a pack.
if [ "$APPLY" = "--apply" ]; then
    Tools/Cleanup/check-pack-refs.sh Assets/3rdParty && echo "GUID scan: clean" \
        || echo "GUID scan: the references above still point into a pack (re-point: Tools/Cleanup/remap-pack-guids.sh)"
    git status --short | head -20
fi

#!/bin/sh
# GLB character (Mixamo rig, A pose) -> T-posed FBX plus JPEG textures under Assets/Art/Models/Characters/<Name>/.
# A Meshy rigged FBX works too: tools/fbx_stage.py stands in for the GLB step and tools/fit_character_fbx.py
# completes the finger chains and fits the height. Set HEIGHT to fit the body to that many meters.
# Usage: tools/convert_character.sh <in.glb | in.fbx> <Name> <file-prefix>
set -e
B=${BLENDER:-$HOME/apps/blender-4.2.23-linux-x64/blender}
src=$1; name=$2; pre=$3; dir=Assets/Art/Models/Characters/$name; tmp=$(mktemp -d)
mkdir -p "$dir"
case "$src" in
  *.fbx|*.FBX)
    "$B" -b --python tools/fbx_stage.py -- "$src" "$tmp/a.fbx" "$tmp/maps" > "$tmp/log1.txt" 2>&1 || { tail -20 "$tmp/log1.txt"; exit 1; }
    [ -f "$tmp/a.fbx" ] || { tail -20 "$tmp/log1.txt"; exit 1; }
    "$B" -b --python tools/tpose_fbx.py -- "$tmp/a.fbx" "$tmp/b.fbx" > "$tmp/log2.txt" 2>&1 || { tail -20 "$tmp/log2.txt"; exit 1; }
    grep -h "^missing mixamorig" "$tmp/log2.txt" || true
    "$B" -b --python tools/fit_character_fbx.py -- "$tmp/b.fbx" "$dir/$pre.fbx" ${HEIGHT:-0} > "$tmp/log3.txt" 2>&1 || { tail -20 "$tmp/log3.txt"; exit 1; }
    grep -h "^fit\|^wrote" "$tmp/log3.txt" || { tail -20 "$tmp/log3.txt"; exit 1; }
    node tools/extract_textures.mjs "$tmp/maps" "$dir/$pre"
    ;;
  *)
    "$B" -b --python tools/glb_to_fbx.py -- "$src" "$tmp/a.fbx" mesh > "$tmp/log1.txt" 2>&1 || { tail -20 "$tmp/log1.txt"; exit 1; }
    "$B" -b --python tools/tpose_fbx.py -- "$tmp/a.fbx" "$dir/$pre.fbx" > "$tmp/log2.txt" 2>&1 || { tail -20 "$tmp/log2.txt"; exit 1; }
    grep -h "missing\|wrote" "$tmp/log2.txt" || true
    node tools/extract_textures.mjs "$src" "$dir/$pre"
    ;;
esac
rm -rf "$tmp" "$dir/$pre.fbm"

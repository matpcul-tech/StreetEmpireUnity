#!/bin/sh
# GLB character (Mixamo rig, A pose) -> T-posed FBX plus JPEG textures under Assets/Art/Models/Characters/<Name>/.
# tpose_fbx.py holds chest and upper-back weights on the spine before the arms are raised, so the
# T-pose bind does not drag the torso with the arm. isolate_shoulder_weights.py repeats that hold
# on the shipped bind and clears any hang shape that pulls the upper back rearward.
# Usage: tools/convert_character.sh <in.glb> <Name> <file-prefix>
set -e
B=${BLENDER:-$HOME/apps/blender-4.2.23-linux-x64/blender}
src=$1; name=$2; pre=$3; dir=Assets/Art/Models/Characters/$name; tmp=$(mktemp -d)
mkdir -p "$dir"
"$B" -b --python tools/glb_to_fbx.py -- "$src" "$tmp/a.fbx" mesh > "$tmp/log1.txt" 2>&1 || { tail -20 "$tmp/log1.txt"; exit 1; }
"$B" -b --python tools/tpose_fbx.py -- "$tmp/a.fbx" "$dir/$pre.fbx" > "$tmp/log2.txt" 2>&1 || { tail -20 "$tmp/log2.txt"; exit 1; }
grep -h "missing\|wrote" "$tmp/log2.txt" || true
"$B" -b --python tools/isolate_shoulder_weights.py -- "$(pwd)" "$dir/$pre.fbx" > "$tmp/log3.txt" 2>&1 || { tail -20 "$tmp/log3.txt"; exit 1; }
grep -h "held\|wrote\|isolated" "$tmp/log3.txt" || true
node tools/extract_textures.mjs "$src" "$dir/$pre"
rm -rf "$tmp" "$dir/$pre.fbm"

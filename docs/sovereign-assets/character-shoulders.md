# Character shoulders

Every shipped character FBX keeps the upper back and the medial chest on the spine and the shoulder. The sleeve and the outer deltoid stay on the arm. A walk, a fight stance, and a punch then move the arm without dragging the torso skin into a crease.

## Why the earlier fix was not enough

PR 161 restored T-pose volume on the 28 older Mixamo bodies and added hang shapes. Live play on `aa58064` still showed `ped-m-2` with the shoulders pulled back in the walk and a dark crease at the shoulder in a punch, while `mech-m-1` beside him stayed clean.

The remaining cause was skin weights, plus the hang shapes:

- `ped-m-2` upper-back vertices still carried a large share of `LeftArm` and `RightArm`. A punch moved that back skin with the arm. `mech-m-1` keeps the same skin on `Spine2` and the shoulder bones.
- `GameBuilder.ArmFix` only moved flank weights below the armpit, and only on `ped-m-1`, `ped-f-1`, `ped-m-2`, and `ped-f-2`. It never touched the upper back, which is where the punch crease sits.
- `ShoulderCorrective` is attached to every NPC through `NpcBody`, including the mugger and turf fighters. It drives `ShoulderHangL` and `ShoulderHangR` only while the arm hangs. A punch and a fight stance leave those shapes off, so the pose uses the FBX weights alone.
- The hang shapes pulled upper-back vertices rearward when the arm hung. That made the walk setback worse.

Humanoid retargeting was not the split. `ped-m-2` and `mech-m-1` take nearly the same walk and punch bone rotations. The mesh weights and the hang shapes were the difference.

## What the files do now

- `tools/isolate_shoulder_weights.py` holds the upper back on the spine and the shoulder on every character FBX, and writes the hang shapes as identity. On a narrow shoulder joint the rear wrap can sit just outside the joint. That skin is still upper back, so the hold keeps it off the arm.
- `tools/tpose_fbx.py` applies the same hold before the A-pose raise and again on the T-pose bind.
- `tools/convert_character.sh` runs that hold on every new conversion.
- `tools/restore_shoulder_volume.py` uses the same hold when the 28 older bodies are rebaked from their source GLBs.
- `tools/shoulder_hang_shape.py` keeps the two shape names and writes identity deltas, so a rerun cannot restore the rearward pull.
- `CharacterShoulderTests` checks that every character keeps a low arm weight on the upper back, and that the hang shapes stay identity.

## Orange rebuild and Locals swap

The baggy `orange-rp-m-1` hoodie still pinched at the outer shoulder and sleeve after the upper-back weight hold. It was rebuilt: the file at `Crews/orange-rp-m-1` now holds the fitted burnt orange jacket body `orange-m-2`, so every orange wiring (player guards, crew wear, role lineup) keeps its slug.

The grey Locals, `ped-m-2`, `ped-m-1`, and `ped-m-1` with the bat, are replaced by `locals-m-1`, `locals-f-1`, and `locals-m-2` with the bat (`GameBuilder.LocalsLooks`). `ped-m-1` and `ped-m-2` stay in `PedLooks[0]` and `PedLooks[2]` as ambient pedestrians.

All four came from the Meshy rigged FBX (Mixamo skeleton, T-pose), with the armature rotation applied, then `tools/tpose_fbx.py` and `tools/isolate_shoulder_weights.py`, the same steps `tools/convert_character.sh` runs after its GLB step. The GLB path put these four in an A-pose bind that the T-pose raise turned blocky at the shoulders, so the FBX source was used. Textures come from the matching GLB through `tools/extract_textures.mjs`. `locals-m-2` has 34 joints (middle finger and thumb only); fingers are optional for Humanoid.

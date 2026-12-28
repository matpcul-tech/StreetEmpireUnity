# Character shoulders

Character shoulders keep the skin weights their rig came with. The rear shoulder wrap shares weight with the upper arm, so when the arm hangs down that skin travels with it and the shoulder stays round.

## Why the PR 164 hold was undone

PR 164 (`aba7622`) pinned the upper back and the rear shoulder wrap to the spine and the shoulder bones on every character, and cleared the hang shapes to identity. In play that left the rear shoulder behind when the arms dropped, and the whole roster showed pointed upper backs and blocky shoulders.

The fix takes those weights off instead of smoothing over them:

- Every character FBX PR 164 changed is back to its exact version from before that commit.
- `mech-m-1` is restored the same way, then `tools/remove_mechanic_rag.py` takes the red rag off again.
- `GameBuilder.ArmFix` is back for `ped-m-1`, `ped-f-1`, `ped-m-2`, and `ped-f-2`. It moves flank weight below the armpit off the arm bones so the shirt sides do not follow the arms.
- `ShoulderCorrective` drives the hang shapes `ShoulderHangL` and `ShoulderHangR` on the 28 older Mixamo bodies while the arm hangs. A raised arm leaves its shape off.

## The pipeline

- `tools/convert_character.sh` runs `tools/glb_to_fbx.py`, `tools/tpose_fbx.py`, and `tools/extract_textures.mjs`. There is no shoulder hold step.
- `tools/tpose_fbx.py` raises an A-pose rig into the T-pose with dual quaternion skinning and keeps the rig's weights.
- `tools/restore_shoulder_volume.py` rebakes the 28 older bodies from their source GLBs, and `tools/shoulder_hang_shape.py` adds their hang correctives after it.

## Tests

- `CharacterShoulderTests` checks the hang correctives, the Humanoid rest pose, and normalized weights on all 67 bodies. `HangingArmsKeepShouldersSmooth` hangs both arms down and checks that the rear shoulder wrap travels with the arm and that the shoulder cap does not spike rearward or outward. `ConvertPipelineHasNoShoulderHold` keeps the hold step out of the tools.
- `ShoulderHangTests` checks the standing player and Unc in play, including the outline of their hanging shoulders.

## Orange rebuild and Locals swap

The file at `Crews/orange-rp-m-1` holds the fitted burnt orange jacket body `orange-m-2`, so every orange wiring (player guards, crew wear, role lineup) keeps its slug.

The grey Locals, `ped-m-2`, `ped-m-1`, and `ped-m-1` with the bat, are replaced by `locals-m-1`, `locals-f-1`, and `locals-m-2` with the bat (`GameBuilder.LocalsLooks`). `ped-m-1` and `ped-m-2` stay in `PedLooks[0]` and `PedLooks[2]` as ambient pedestrians.

All four came from the Meshy rigged FBX (Mixamo skeleton, T-pose), with the armature rotation applied, then `tools/tpose_fbx.py`, the same step `tools/convert_character.sh` runs after its GLB step. The GLB path put these four in an A-pose bind that the T-pose raise turned blocky at the shoulders, so the FBX source was used. Textures come from the matching GLB through `tools/extract_textures.mjs`. All four have the 52 bone Mixamo skeleton: `locals-m-1` had its helper bones merged onto their parents, and `locals-m-2` had the missing finger chains added. Both are scaled to 1.92 m.

These four were converted again without the shoulder hold. Their mesh and weights come from that clean conversion, and their skeleton is the one PR 171 shipped.
